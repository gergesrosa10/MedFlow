using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Appointment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    // Donor side:        AvailableSlots, Book, MyAppointments, Cancel (own appointment)
    // Organization side: ManageAppointments, Manage, Confirm, Cancel, Complete, NoShow
    //
    // Capacity rules (slot.AvailableCapacity = slot.Capacity - bookings that are not Cancelled):
    //   Pending, Confirmed          -> use capacity
    //   Completed, NoShow           -> keep using capacity (never released)
    //   Cancelled                   -> capacity is given back
    //
    // Booking, cancelling, editing and deactivating a slot all take the SLOT row lock first
    // (a one-row UPDATE) and only then touch appointments. Same lock order everywhere = no
    // deadlocks, and two people can never take the last place.
    [Authorize]
    public class AppointmentController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const string HiddenOrganizationName = "Participating organization";
        private const string SlotGoneMessage = "This slot is no longer available. Please choose another one.";

        public AppointmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Shared view Views/Shared/NoOrganization.cshtml (the controller's own folder is searched first,
        // so another controller with its own NoOrganization view, like Inventory, is not affected)
        private IActionResult NoOrganizationResult()
        {
            ViewData["Purpose"] = "manage appointments";
            return View("NoOrganization");
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private record DonorInfo(int DonorProfileId, int BloodTypeId);

        private record SlotInfo(
            int SlotID,
            int OrganizationID,
            string OrganizationName,
            string FacilityLocation,
            DateOnly AppointmentDate,
            TimeOnly StartTime,
            TimeOnly EndTime,
            int AvailableCapacity);

        // ---------- shared helpers ----------

        // The logged-in user's APPROVED and ACTIVE organization (same rule as InventoryController).
        private async Task<int?> GetMyOrganizationIdAsync()
        {
            var userId = CurrentUserId;

            return await _context.OrganizationUsers
                .Where(ou => ou.UserID == userId
                          && ou.Organization.VerificationStatus == VerificationStatus.Approved
                          && ou.Organization.OrganizationStatus == OrganizationStatus.Active)
                .Select(ou => (int?)ou.OrganizationID)
                .FirstOrDefaultAsync();
        }

        // Booking needs an ACTIVE donor profile (same rule as DonorResponseController).
        private async Task<DonorInfo?> GetMyActiveDonorAsync()
        {
            var userId = CurrentUserId;
            return await _context.DonorProfiles
                .AsNoTracking()
                .Where(p => p.UserID == userId && p.DonorStatus == DonorStatus.Active)
                .Select(p => new DonorInfo(p.DonorProfileID, p.BloodtypeID))
                .FirstOrDefaultAsync();
        }

        private IActionResult NoDonorProfile()
        {
            TempData["Error"] = "You need an active donor profile to book a donation appointment.";
            return RedirectToAction("Index", "DonorProfile");
        }

        // Slot date and time are compared with UTC, like the other controllers do with their dates.
        private static bool HasStarted(DateOnly date, TimeOnly start) => date.ToDateTime(start) <= DateTime.UtcNow;

        private static string When(DateOnly date, TimeOnly start) => $"{date:yyyy-MM-dd} at {start:HH:mm}";

        private static Notification NewNotification(int userId, string type, string title, string message, DateTime now) =>
            new Notification
            {
                UserID = userId,
                Title = title,
                Message = message,
                NotificationType = type,
                IsRead = false,
                CreatedAt = now
            };

        // Slots a donor may book right now: Available, has room, not started, and the
        // organization is approved and active.
        private IQueryable<AppointmentSlot> BookableSlotsQuery()
        {
            var now = DateTime.UtcNow;
            var today = DateOnly.FromDateTime(now);
            var time = TimeOnly.FromDateTime(now);

            return _context.AppointmentSlots
                .Where(s => s.SlotStatus == SlotStatus.Available
                         && s.AvailableCapacity > 0
                         && (s.AppointmentDate > today || (s.AppointmentDate == today && s.StartTime > time))
                         && s.Organization.VerificationStatus == VerificationStatus.Approved
                         && s.Organization.OrganizationStatus == OrganizationStatus.Active);
        }

        // ---------- public visibility (HospitalPublicSettings) ----------

        private async Task<Dictionary<int, HospitalPublicSettings>> LoadSettingsAsync(List<int> organizationIds)
        {
            var list = await _context.HospitalPublicSettings
                .AsNoTracking()
                .Where(h => organizationIds.Contains(h.OrganizationID))
                .OrderBy(h => h.SettingID)
                .ToListAsync();

            return list.GroupBy(h => h.OrganizationID).ToDictionary(g => g.Key, g => g.First());
        }

        private static bool ShowsAppointments(Dictionary<int, HospitalPublicSettings> settings, int organizationId) =>
            settings.TryGetValue(organizationId, out var h)
                ? h.ShowAppointmentAvailability
                : VisibilityController.DefaultShowAppointmentAvailability;

        private static string PublicName(Dictionary<int, HospitalPublicSettings> settings, int organizationId, string name)
        {
            var show = settings.TryGetValue(organizationId, out var h)
                ? h.ShowOrganizationName
                : VisibilityController.DefaultShowOrganizationName;
            return show ? name : HiddenOrganizationName;
        }

        private static string? PublicLocation(Dictionary<int, HospitalPublicSettings> settings, int organizationId, string location)
        {
            var show = settings.TryGetValue(organizationId, out var h)
                ? h.ShowLocation
                : VisibilityController.DefaultShowLocation;
            return show ? location : null;
        }

        // One bookable slot, or null when it cannot be booked (full, started, inactive,
        // organization not approved/active, or appointment availability switched off).
        private async Task<SlotInfo?> LoadBookableSlotAsync(int slotId)
        {
            var slot = await BookableSlotsQuery()
                .AsNoTracking()
                .Where(s => s.SlotID == slotId)
                .Select(s => new SlotInfo(
                    s.SlotID,
                    s.OrganizationID,
                    s.Organization.OrganizationName,
                    s.Organization.Facility.Location,
                    s.AppointmentDate,
                    s.StartTime,
                    s.EndTime,
                    s.AvailableCapacity))
                .FirstOrDefaultAsync();

            if (slot == null) return null;

            var settings = await LoadSettingsAsync(new List<int> { slot.OrganizationID });
            return ShowsAppointments(settings, slot.OrganizationID) ? slot : null;
        }

        // ---------- request-based booking rules ----------

        // Returns an error text, or null when this donor may book for this request:
        // valid open request, not my own, I showed interest (Interested), no active appointment for it yet.
        private async Task<string?> ValidateRequestForBookingAsync(int requestId, DonorInfo donor)
        {
            var userId = CurrentUserId;
            var now = DateTime.UtcNow;

            var request = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Where(r => r.RequestID == requestId)
                .Select(r => new { r.UserID, r.RequestStatus, r.ExpiresAt })
                .FirstOrDefaultAsync();

            if (request == null)
                return "The blood request was not found.";

            if (request.UserID == userId)
                return "You cannot book a donation appointment for your own request.";

            if ((request.RequestStatus != IndividualRequestStatus.Active
                 && request.RequestStatus != IndividualRequestStatus.PartiallyFulfilled)
                || request.ExpiresAt <= now)
                return "This blood request is no longer open.";

            var interested = await _context.DonorResponses
                .AnyAsync(d => d.RequestID == requestId
                            && d.DonorProfileID == donor.DonorProfileId
                            && d.ResponseStatus == DonorResponseStatus.Interested);

            if (!interested)
                return "Show interest in this request first, then you can book an appointment for it.";

            var hasActive = await _context.Appointments
                .AnyAsync(a => a.RequestID == requestId
                            && a.UserID == userId
                            && (a.AppointmentStatus == AppointmentStatus.Pending
                             || a.AppointmentStatus == AppointmentStatus.Confirmed));

            if (hasActive)
                return "You already have an active appointment for this request.";

            return null;
        }

        private async Task<List<SelectListItem>> GetInterestedRequestItemsAsync(int donorProfileId)
        {
            var userId = CurrentUserId;
            var now = DateTime.UtcNow;

            var rows = await _context.DonorResponses
                .AsNoTracking()
                .Where(d => d.DonorProfileID == donorProfileId
                         && d.ResponseStatus == DonorResponseStatus.Interested
                         && d.Request.UserID != userId
                         && (d.Request.RequestStatus == IndividualRequestStatus.Active
                             || d.Request.RequestStatus == IndividualRequestStatus.PartiallyFulfilled)
                         && d.Request.ExpiresAt > now)
                .OrderByDescending(d => d.Request.CreatedAt)
                .Select(d => new
                {
                    d.RequestID,
                    BloodType = d.Request.BloodType.BloodTypeName,
                    Facility = d.Request.Facility.FacilityName
                })
                .ToListAsync();

            return rows
                .Select(r => new SelectListItem(
                    $"Request #{r.RequestID} - {r.BloodType} at {r.Facility}",
                    r.RequestID.ToString()))
                .ToList();
        }

        private async Task<string?> GetRequestSummaryAsync(int requestId)
        {
            var r = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Where(x => x.RequestID == requestId)
                .Select(x => new { x.RequestID, BloodType = x.BloodType.BloodTypeName, Facility = x.Facility.FacilityName })
                .FirstOrDefaultAsync();

            return r == null ? null : $"Request #{r.RequestID} - {r.BloodType} at {r.Facility}";
        }

        // =====================================================================
        // DONOR SIDE
        // =====================================================================

        // GET: /Appointment/AvailableSlots?requestId=5   (no requestId = general voluntary donation)
        public async Task<IActionResult> AvailableSlots(int? requestId)
        {
            var donor = await GetMyActiveDonorAsync();
            if (donor == null) return NoDonorProfile();

            var userId = CurrentUserId;

            var vm = new AvailableSlotsViewModel
            {
                InterestedRequests = await GetInterestedRequestItemsAsync(donor.DonorProfileId)
            };

            if (requestId.HasValue)
            {
                var error = await ValidateRequestForBookingAsync(requestId.Value, donor);
                if (error == null) vm.RequestID = requestId;
                else vm.ErrorMessage = error;
            }

            var rows = await BookableSlotsQuery()
                .AsNoTracking()
                .OrderBy(s => s.AppointmentDate)
                .ThenBy(s => s.StartTime)
                .Select(s => new
                {
                    s.SlotID,
                    s.OrganizationID,
                    OrganizationName = s.Organization.OrganizationName,
                    Location = s.Organization.Facility.Location,
                    s.AppointmentDate,
                    s.StartTime,
                    s.EndTime,
                    s.AvailableCapacity,
                    AlreadyBooked = s.Appointments
                        .Any(a => a.UserID == userId && a.AppointmentStatus != AppointmentStatus.Cancelled)
                })
                .ToListAsync();

            var settings = await LoadSettingsAsync(rows.Select(r => r.OrganizationID).Distinct().ToList());

            vm.Slots = rows
                .Where(r => ShowsAppointments(settings, r.OrganizationID))
                .Select(r => new AvailableSlotItem
                {
                    SlotID = r.SlotID,
                    OrganizationName = PublicName(settings, r.OrganizationID, r.OrganizationName),
                    Location = PublicLocation(settings, r.OrganizationID, r.Location),
                    AppointmentDate = r.AppointmentDate,
                    StartTime = r.StartTime,
                    EndTime = r.EndTime,
                    AvailableCapacity = r.AvailableCapacity,
                    AlreadyBooked = r.AlreadyBooked
                })
                .ToList();

            return View(vm);
        }

        // GET: /Appointment/Book?slotId=3&requestId=5
        public async Task<IActionResult> Book(int slotId, int? requestId)
        {
            var donor = await GetMyActiveDonorAsync();
            if (donor == null) return NoDonorProfile();

            var slot = await LoadBookableSlotAsync(slotId);
            if (slot == null)
            {
                TempData["Error"] = SlotGoneMessage;
                return RedirectToAction(nameof(AvailableSlots), new { requestId });
            }

            string? summary = null;
            if (requestId.HasValue)
            {
                var error = await ValidateRequestForBookingAsync(requestId.Value, donor);
                if (error != null)
                {
                    TempData["Error"] = error;
                    return RedirectToAction(nameof(AvailableSlots));
                }
                summary = await GetRequestSummaryAsync(requestId.Value);
            }

            var userId = CurrentUserId;
            var alreadyBooked = await _context.Appointments
                .AnyAsync(a => a.SlotID == slotId && a.UserID == userId
                            && a.AppointmentStatus != AppointmentStatus.Cancelled);
            if (alreadyBooked)
            {
                TempData["Error"] = "You already have a booking on this slot.";
                return RedirectToAction(nameof(MyAppointments));
            }

            return View(await BuildBookViewModelAsync(slot, requestId, summary));
        }

        private async Task<BookAppointmentViewModel> BuildBookViewModelAsync(SlotInfo slot, int? requestId, string? summary)
        {
            var settings = await LoadSettingsAsync(new List<int> { slot.OrganizationID });

            return new BookAppointmentViewModel
            {
                SlotID = slot.SlotID,
                RequestID = requestId,
                OrganizationName = PublicName(settings, slot.OrganizationID, slot.OrganizationName),
                Location = PublicLocation(settings, slot.OrganizationID, slot.FacilityLocation),
                AppointmentDate = slot.AppointmentDate,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                AvailableCapacity = slot.AvailableCapacity,
                RequestSummary = summary
            };
        }

        // POST: /Appointment/Book
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Book(BookAppointmentViewModel vm)
        {
            var donor = await GetMyActiveDonorAsync();
            if (donor == null) return NoDonorProfile();

            // Everything shown on the page is read again from the database - only SlotID and RequestID are trusted as input
            var slot = await LoadBookableSlotAsync(vm.SlotID);
            if (slot == null)
            {
                TempData["Error"] = SlotGoneMessage;
                return RedirectToAction(nameof(AvailableSlots), new { requestId = vm.RequestID });
            }

            // Request-Based Donation: valid request + RequestID set.  General Donation: RequestID stays NULL.
            if (vm.RequestID.HasValue)
            {
                var error = await ValidateRequestForBookingAsync(vm.RequestID.Value, donor);
                if (error != null)
                {
                    TempData["Error"] = error;
                    return RedirectToAction(nameof(AvailableSlots));
                }
            }

            var userId = CurrentUserId;
            var now = DateTime.UtcNow;

            await using var tx = await _context.Database.BeginTransactionAsync();

            // 1) Take one place. The UPDATE only succeeds while the slot is Available and has room,
            //    and it keeps the slot row locked until commit, so concurrent bookings queue up here.
            var taken = await _context.AppointmentSlots
                .Where(s => s.SlotID == vm.SlotID
                         && s.SlotStatus == SlotStatus.Available
                         && s.AvailableCapacity > 0)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AvailableCapacity, x => x.AvailableCapacity - 1)
                    .SetProperty(x => x.UpdatedAt, now));

            if (taken == 0)
            {
                TempData["Error"] = SlotGoneMessage;
                return RedirectToAction(nameof(AvailableSlots), new { requestId = vm.RequestID });
            }

            // 2) No duplicate booking (checked while holding the slot lock, so a double click cannot slip through)
            var duplicate = await _context.Appointments
                .AnyAsync(a => a.SlotID == vm.SlotID && a.UserID == userId
                            && a.AppointmentStatus != AppointmentStatus.Cancelled);

            if (duplicate)
            {
                TempData["Error"] = "You already have a booking on this slot.";
                return RedirectToAction(nameof(MyAppointments));   // transaction is rolled back, the place is not lost
            }

            _context.Appointments.Add(new Appointment
            {
                SlotID = vm.SlotID,
                UserID = userId,
                DonorProfileID = donor.DonorProfileId,
                RequestID = vm.RequestID,
                AppointmentType = vm.RequestID.HasValue
                    ? AppointmentType.RequestBasedDonation
                    : AppointmentType.GeneralDonation,
                AppointmentStatus = AppointmentStatus.Pending,
                CreatedAt = now,
                UpdatedAt = now
            });

            _context.Notifications.Add(NewNotification(
                userId,
                "AppointmentBooked",
                "Appointment booked",
                $"Your appointment at {slot.OrganizationName} on {When(slot.AppointmentDate, slot.StartTime)} was booked " +
                "and is waiting for the facility to confirm it. A booking does not guarantee medical eligibility.",
                now));

            await _context.SaveChangesAsync();

            // 3) Last place taken -> the slot is Full
            await _context.AppointmentSlots
                .Where(s => s.SlotID == vm.SlotID
                         && s.AvailableCapacity == 0
                         && s.SlotStatus == SlotStatus.Available)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SlotStatus, SlotStatus.Full));

            await tx.CommitAsync();

            TempData["Success"] = "Your appointment was booked. It will be confirmed by the facility.";
            return RedirectToAction(nameof(MyAppointments));
        }

        // GET: /Appointment/MyAppointments
        public async Task<IActionResult> MyAppointments()
        {
            var userId = CurrentUserId;

            var list = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.UserID == userId)
                .OrderByDescending(a => a.Slot.AppointmentDate)
                .ThenByDescending(a => a.Slot.StartTime)
                .Select(a => new MyAppointmentViewModel
                {
                    AppointmentID = a.AppointmentID,
                    // The donor sees the full organization details of their own booking
                    OrganizationName = a.Slot.Organization.OrganizationName,
                    OrganizationAddress = a.Slot.Organization.Address,
                    AppointmentDate = a.Slot.AppointmentDate,
                    StartTime = a.Slot.StartTime,
                    EndTime = a.Slot.EndTime,
                    AppointmentType = a.AppointmentType,
                    RequestID = a.RequestID,
                    AppointmentStatus = a.AppointmentStatus,
                    CreatedAt = a.CreatedAt
                })
                .ToListAsync();

            foreach (var item in list)
            {
                item.CanCancel = (item.AppointmentStatus == AppointmentStatus.Pending
                               || item.AppointmentStatus == AppointmentStatus.Confirmed)
                              && !HasStarted(item.AppointmentDate, item.StartTime);
            }

            return View(list);
        }

        // =====================================================================
        // CANCEL (donor: own appointment, fromManage=false | organization: its own slot, fromManage=true)
        // =====================================================================

        // POST: /Appointment/Cancel/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, bool fromManage = false)
        {
            var info = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.AppointmentID == id)
                .Select(a => new
                {
                    a.UserID,
                    a.SlotID,
                    OrganizationID = a.Slot.OrganizationID,
                    OrganizationName = a.Slot.Organization.OrganizationName,
                    a.Slot.AppointmentDate,
                    a.Slot.StartTime
                })
                .FirstOrDefaultAsync();

            if (info == null) return NotFound();

            if (fromManage)
            {
                var orgId = await GetMyOrganizationIdAsync();
                if (orgId == null) return NoOrganizationResult();
                if (info.OrganizationID != orgId) return NotFound();
            }
            else
            {
                if (info.UserID != CurrentUserId) return NotFound();

                if (HasStarted(info.AppointmentDate, info.StartTime))
                {
                    TempData["Error"] = "This appointment has already started and can no longer be cancelled.";
                    return RedirectToAction(nameof(MyAppointments));
                }
            }

            IActionResult back = fromManage
                ? RedirectToAction(nameof(Manage), new { id })
                : RedirectToAction(nameof(MyAppointments));

            var now = DateTime.UtcNow;

            await using var tx = await _context.Database.BeginTransactionAsync();

            // Slot row lock first (same order as booking), then the appointment
            await _context.AppointmentSlots
                .Where(s => s.SlotID == info.SlotID)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, now));

            // Only Pending or Confirmed can be cancelled; the status check makes a double cancel harmless
            var changed = await _context.Appointments
                .Where(a => a.AppointmentID == id
                         && (a.AppointmentStatus == AppointmentStatus.Pending
                          || a.AppointmentStatus == AppointmentStatus.Confirmed))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AppointmentStatus, AppointmentStatus.Cancelled)
                    .SetProperty(x => x.UpdatedAt, now));

            if (changed == 0)
            {
                TempData["Error"] = "This appointment can no longer be cancelled.";
                return back;
            }

            // Cancelled appointments give their place back
            await _context.AppointmentSlots
                .Where(s => s.SlotID == info.SlotID && s.AvailableCapacity < s.Capacity)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AvailableCapacity, x => x.AvailableCapacity + 1));

            // A Full slot has room again (an Inactive slot stays Inactive)
            await _context.AppointmentSlots
                .Where(s => s.SlotID == info.SlotID
                         && s.SlotStatus == SlotStatus.Full
                         && s.AvailableCapacity > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SlotStatus, SlotStatus.Available));

            if (fromManage)
            {
                _context.Notifications.Add(NewNotification(
                    info.UserID,
                    "AppointmentCancelled",
                    "Appointment cancelled",
                    $"Your appointment at {info.OrganizationName} on {When(info.AppointmentDate, info.StartTime)} was cancelled by the facility.",
                    now));
                await _context.SaveChangesAsync();
            }

            await tx.CommitAsync();

            TempData["Success"] = "The appointment was cancelled.";
            return back;
        }

        // =====================================================================
        // ORGANIZATION SIDE
        // =====================================================================

        private static readonly Expression<Func<Appointment, ManageAppointmentViewModel>> ToManageViewModel =
            a => new ManageAppointmentViewModel
            {
                AppointmentID = a.AppointmentID,
                DonorName = a.User.FullName,
                DonorBloodType = a.DonorProfile.Bloodtype.BloodTypeName,
                AppointmentType = a.AppointmentType,
                RequestID = a.RequestID,
                AppointmentStatus = a.AppointmentStatus,
                AppointmentDate = a.Slot.AppointmentDate,
                StartTime = a.Slot.StartTime,
                EndTime = a.Slot.EndTime,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt
            };

        // Which buttons are allowed:
        //   Pending   -> Confirm, Cancel
        //   Confirmed -> Cancel, Complete / NoShow (only once the appointment time has started)
        //   Cancelled, Completed, NoShow -> nothing
        private static void SetAllowedActions(ManageAppointmentViewModel m)
        {
            var pending = m.AppointmentStatus == AppointmentStatus.Pending;
            var confirmed = m.AppointmentStatus == AppointmentStatus.Confirmed;
            var started = HasStarted(m.AppointmentDate, m.StartTime);

            m.CanConfirm = pending;
            m.CanCancel = pending || confirmed;
            m.CanComplete = confirmed && started;
            m.CanNoShow = confirmed && started;
        }

        // GET: /Appointment/ManageAppointments?status=Pending
        public async Task<IActionResult> ManageAppointments(AppointmentStatus? status)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            var query = _context.Appointments
                .AsNoTracking()
                .Where(a => a.Slot.OrganizationID == orgId);

            if (status.HasValue)
                query = query.Where(a => a.AppointmentStatus == status.Value);

            var list = await query
                .OrderByDescending(a => a.Slot.AppointmentDate)
                .ThenByDescending(a => a.Slot.StartTime)
                .ThenBy(a => a.AppointmentID)
                .Select(ToManageViewModel)
                .ToListAsync();

            foreach (var item in list) SetAllowedActions(item);

            ViewData["Status"] = status;
            return View(list);
        }

        // GET: /Appointment/Manage/5
        public async Task<IActionResult> Manage(int id)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            // Only appointments on slots of MY organization
            var vm = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.AppointmentID == id && a.Slot.OrganizationID == orgId)
                .Select(ToManageViewModel)
                .FirstOrDefaultAsync();

            if (vm == null) return NotFound();

            SetAllowedActions(vm);
            return View(vm);
        }

        // POST: /Appointment/Confirm/5     Pending -> Confirmed
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Confirm(int id) =>
            ChangeStatusAsync(
                id,
                expected: AppointmentStatus.Pending,
                target: AppointmentStatus.Confirmed,
                requiresStart: false,
                errorText: "Only a Pending appointment can be confirmed.",
                successText: "The appointment was confirmed.",
                notificationType: "AppointmentConfirmed",
                title: "Appointment confirmed",
                messageFormat: "Your appointment at {0} on {1} was confirmed by the facility. " +
                               "Confirmation does not guarantee medical eligibility.");

        // POST: /Appointment/Complete/5    Confirmed -> Completed
        // Only the appointment status changes. Blood inventory and blood requests are NOT touched,
        // and nothing here claims that a donation was medically completed.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Complete(int id) =>
            ChangeStatusAsync(
                id,
                expected: AppointmentStatus.Confirmed,
                target: AppointmentStatus.Completed,
                requiresStart: true,
                errorText: "Only a Confirmed appointment can be marked as completed.",
                successText: "The appointment was marked as completed.",
                notificationType: "AppointmentCompleted",
                title: "Appointment completed",
                messageFormat: "The facility marked your appointment at {0} on {1} as completed.");

        // POST: /Appointment/NoShow/5      Confirmed -> NoShow
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> NoShow(int id) =>
            ChangeStatusAsync(
                id,
                expected: AppointmentStatus.Confirmed,
                target: AppointmentStatus.NoShow,
                requiresStart: true,
                errorText: "Only a Confirmed appointment can be marked as a no-show.",
                successText: "The appointment was marked as a no-show.",
                notificationType: "AppointmentNoShow",
                title: "Appointment missed",
                messageFormat: "The facility marked your appointment at {0} on {1} as missed (no-show).");

        // Status change that does NOT change capacity: Confirm, Complete, NoShow.
        // The UPDATE checks the current status itself, so two clicks / two staff members cannot both succeed.
        private async Task<IActionResult> ChangeStatusAsync(
            int id,
            AppointmentStatus expected,
            AppointmentStatus target,
            bool requiresStart,
            string errorText,
            string successText,
            string notificationType,
            string title,
            string messageFormat)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            var info = await _context.Appointments
                .AsNoTracking()
                .Where(a => a.AppointmentID == id && a.Slot.OrganizationID == orgId)
                .Select(a => new
                {
                    a.UserID,
                    OrganizationName = a.Slot.Organization.OrganizationName,
                    a.Slot.AppointmentDate,
                    a.Slot.StartTime
                })
                .FirstOrDefaultAsync();

            if (info == null) return NotFound();

            if (requiresStart && !HasStarted(info.AppointmentDate, info.StartTime))
            {
                TempData["Error"] = "This status can only be set once the appointment time has started.";
                return RedirectToAction(nameof(Manage), new { id });
            }

            var now = DateTime.UtcNow;

            await using var tx = await _context.Database.BeginTransactionAsync();

            var changed = await _context.Appointments
                .Where(a => a.AppointmentID == id && a.AppointmentStatus == expected)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AppointmentStatus, target)
                    .SetProperty(x => x.UpdatedAt, now));

            if (changed == 0)
            {
                TempData["Error"] = errorText;
                return RedirectToAction(nameof(Manage), new { id });
            }

            _context.Notifications.Add(NewNotification(
                info.UserID,
                notificationType,
                title,
                string.Format(messageFormat, info.OrganizationName, When(info.AppointmentDate, info.StartTime)),
                now));

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = successText;
            return RedirectToAction(nameof(Manage), new { id });
        }
    }
}
