using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Slot;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize]
    public class SlotController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SlotController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Shared view Views/Shared/NoOrganization.cshtml (the controller's own folder is searched first,
        // so another controller with its own NoOrganization view, like Inventory, is not affected)
        private IActionResult NoOrganizationResult()
        {
            ViewData["Purpose"] = "manage appointment slots";
            return View("NoOrganization");
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Returns the OrganizationID of the logged-in user's APPROVED and ACTIVE organization.
        // Returns null if the user does not belong to such an organization.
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

        // Slot date and time are compared with UTC, like the other controllers do with their dates.
        private static bool HasEnded(DateOnly date, TimeOnly end) => date.ToDateTime(end) <= DateTime.UtcNow;

        // Slots are never deleted, so Cancelled is the only status that gives capacity back.
        private Task<int> CountBookedAsync(int slotId) =>
            _context.Appointments.CountAsync(a => a.SlotID == slotId
                                               && a.AppointmentStatus != AppointmentStatus.Cancelled);

        private void ValidateSchedule(SlotFormViewModel vm)
        {
            if (vm.StartTime.HasValue && vm.EndTime.HasValue && vm.EndTime.Value <= vm.StartTime.Value)
                ModelState.AddModelError(nameof(vm.EndTime), "The end time must be after the start time.");

            if (vm.AppointmentDate.HasValue && vm.StartTime.HasValue
                && vm.AppointmentDate.Value.ToDateTime(vm.StartTime.Value) < DateTime.UtcNow)
                ModelState.AddModelError(nameof(vm.AppointmentDate), "The slot cannot start in the past.");
        }

        // GET: /Slot
        public async Task<IActionResult> Index()
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            var slots = await _context.AppointmentSlots
                .AsNoTracking()
                .Where(s => s.OrganizationID == orgId)
                .OrderByDescending(s => s.AppointmentDate)
                .ThenByDescending(s => s.StartTime)
                .Select(s => new SlotListViewModel
                {
                    SlotID = s.SlotID,
                    AppointmentDate = s.AppointmentDate,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Capacity = s.Capacity,
                    AvailableCapacity = s.AvailableCapacity,
                    SlotStatus = s.SlotStatus,
                    BookedCount = s.Appointments
                        .Count(a => a.AppointmentStatus != AppointmentStatus.Cancelled),
                    ActiveBookings = s.Appointments
                        .Count(a => a.AppointmentStatus == AppointmentStatus.Pending
                                 || a.AppointmentStatus == AppointmentStatus.Confirmed)
                })
                .ToListAsync();

            foreach (var slot in slots)
            {
                slot.CanEdit = slot.SlotStatus != SlotStatus.Inactive && !HasEnded(slot.AppointmentDate, slot.EndTime);
                slot.CanDeactivate = slot.SlotStatus != SlotStatus.Inactive && slot.ActiveBookings == 0;
            }

            return View(slots);
        }

        // GET: /Slot/Create
        public async Task<IActionResult> Create()
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            return View(new SlotFormViewModel
            {
                AppointmentDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        }

        // POST: /Slot/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SlotFormViewModel vm)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            ValidateSchedule(vm);

            if (!ModelState.IsValid) return View(vm);

            var now = DateTime.UtcNow;
            var slot = new AppointmentSlot
            {
                OrganizationID = orgId.Value,
                AppointmentDate = vm.AppointmentDate!.Value,
                StartTime = vm.StartTime!.Value,
                EndTime = vm.EndTime!.Value,
                Capacity = vm.Capacity!.Value,
                AvailableCapacity = vm.Capacity.Value,
                SlotStatus = SlotStatus.Available,
                CreatedAt = now,
                UpdatedAt = now
            };

            _context.AppointmentSlots.Add(slot);
            await _context.SaveChangesAsync();

            TempData["Success"] = "The appointment slot was created.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Slot/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            // Only slots of MY organization can be opened
            var slot = await _context.AppointmentSlots
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SlotID == id && s.OrganizationID == orgId);

            if (slot == null) return NotFound();

            if (slot.SlotStatus == SlotStatus.Inactive || HasEnded(slot.AppointmentDate, slot.EndTime))
            {
                TempData["Error"] = "This slot can no longer be edited.";
                return RedirectToAction(nameof(Index));
            }

            var booked = await CountBookedAsync(id);

            return View(new SlotFormViewModel
            {
                SlotID = slot.SlotID,
                AppointmentDate = slot.AppointmentDate,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity,
                BookedCount = booked,
                ScheduleLocked = booked > 0
            });
        }

        // POST: /Slot/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, SlotFormViewModel vm)
        {
            if (id != vm.SlotID) return BadRequest();

            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            var slot = await _context.AppointmentSlots
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SlotID == id && s.OrganizationID == orgId);

            if (slot == null) return NotFound();

            if (slot.SlotStatus == SlotStatus.Inactive || HasEnded(slot.AppointmentDate, slot.EndTime))
            {
                TempData["Error"] = "This slot can no longer be edited.";
                return RedirectToAction(nameof(Index));
            }

            var booked = await CountBookedAsync(id);
            ApplyScheduleRules(vm, slot, booked);

            if (!ModelState.IsValid)
            {
                vm.BookedCount = booked;
                vm.ScheduleLocked = booked > 0;
                return View(vm);
            }

            var now = DateTime.UtcNow;

            await using var tx = await _context.Database.BeginTransactionAsync();

            // Take the row lock first. Booking and cancelling take the same lock, so the
            // count below cannot change until this transaction ends.
            var locked = await _context.AppointmentSlots
                .Where(s => s.SlotID == id && s.OrganizationID == orgId && s.SlotStatus != SlotStatus.Inactive)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, now));

            if (locked == 0)
            {
                TempData["Error"] = "This slot can no longer be edited.";
                return RedirectToAction(nameof(Index));
            }

            var consumed = await CountBookedAsync(id);

            // Bookings may have appeared since the first check: re-apply the rules to the fresh count
            if (consumed != booked)
            {
                ModelState.Clear();
                ApplyScheduleRules(vm, slot, consumed);
            }

            if (!ModelState.IsValid)
            {
                vm.BookedCount = consumed;
                vm.ScheduleLocked = consumed > 0;
                return View(vm);
            }

            var newCapacity = vm.Capacity!.Value;
            var newAvailable = newCapacity - consumed;
            var newStatus = newAvailable > 0 ? SlotStatus.Available : SlotStatus.Full;
            var newDate = vm.AppointmentDate!.Value;
            var newStart = vm.StartTime!.Value;
            var newEnd = vm.EndTime!.Value;

            await _context.AppointmentSlots
                .Where(s => s.SlotID == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.AppointmentDate, newDate)
                    .SetProperty(x => x.StartTime, newStart)
                    .SetProperty(x => x.EndTime, newEnd)
                    .SetProperty(x => x.Capacity, newCapacity)
                    .SetProperty(x => x.AvailableCapacity, newAvailable)
                    .SetProperty(x => x.SlotStatus, newStatus)
                    .SetProperty(x => x.UpdatedAt, now));

            await tx.CommitAsync();

            TempData["Success"] = "The appointment slot was updated.";
            return RedirectToAction(nameof(Index));
        }

        // Edit rules:
        //  - capacity can never go below the bookings that already use capacity
        //  - when bookings exist the date and time are locked (donors booked that time)
        private void ApplyScheduleRules(SlotFormViewModel vm, AppointmentSlot slot, int booked)
        {
            if (booked > 0)
            {
                // Ignore whatever was posted for the schedule and keep the stored values
                vm.AppointmentDate = slot.AppointmentDate;
                vm.StartTime = slot.StartTime;
                vm.EndTime = slot.EndTime;
                ModelState.Remove(nameof(vm.AppointmentDate));
                ModelState.Remove(nameof(vm.StartTime));
                ModelState.Remove(nameof(vm.EndTime));
            }
            else
            {
                ValidateSchedule(vm);
            }

            if (vm.Capacity.HasValue && vm.Capacity.Value < booked)
                ModelState.AddModelError(nameof(vm.Capacity),
                    $"Capacity cannot be lower than the {booked} existing booking(s).");
        }

        // POST: /Slot/Deactivate/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return NoOrganizationResult();

            var slot = await _context.AppointmentSlots
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SlotID == id && s.OrganizationID == orgId);

            if (slot == null) return NotFound();

            if (slot.SlotStatus == SlotStatus.Inactive)
            {
                TempData["Error"] = "This slot is already inactive.";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;

            await using var tx = await _context.Database.BeginTransactionAsync();

            // Same row lock as booking, so no booking can slip in between the check and the update
            var locked = await _context.AppointmentSlots
                .Where(s => s.SlotID == id && s.OrganizationID == orgId && s.SlotStatus != SlotStatus.Inactive)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, now));

            if (locked == 0)
            {
                TempData["Error"] = "This slot is already inactive.";
                return RedirectToAction(nameof(Index));
            }

            var activeBookings = await _context.Appointments
                .CountAsync(a => a.SlotID == id
                              && (a.AppointmentStatus == AppointmentStatus.Pending
                               || a.AppointmentStatus == AppointmentStatus.Confirmed));

            if (activeBookings > 0)
            {
                TempData["Error"] = $"This slot has {activeBookings} Pending or Confirmed booking(s). " +
                                    "Cancel them first, then deactivate the slot.";
                return RedirectToAction(nameof(Index));
            }

            // The slot is kept (never deleted) so its appointment history stays intact
            await _context.AppointmentSlots
                .Where(s => s.SlotID == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.SlotStatus, SlotStatus.Inactive)
                    .SetProperty(x => x.UpdatedAt, now));

            await tx.CommitAsync();

            TempData["Success"] = "The slot was deactivated.";
            return RedirectToAction(nameof(Index));
        }
    }
}
