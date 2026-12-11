using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Request;
using MedFlow.ViewModels.DonorResponse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize(Roles = "Individual")]   // BR-07: only individual users create individual requests
    public class RequestController : Controller
    {
        private readonly ApplicationDbContext _context;

        // Used when the user does not give a "needed by" date
        private const int DefaultExpiryDays = 30;

        // FR-29: configurable limit on simultaneously active requests per individual
        private const int MaxActiveRequests = 3;

        public RequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private static bool IsEditable(IndividualRequestStatus s) =>
            s == IndividualRequestStatus.Pending || s == IndividualRequestStatus.Active;

        private static bool IsCancellable(IndividualRequestStatus s) =>
            s == IndividualRequestStatus.Pending ||
            s == IndividualRequestStatus.Active ||
            s == IndividualRequestStatus.PartiallyFulfilled;

        private static DateTime CalculateExpiry(DateOnly? neededBy, DateTime createdAt) =>
            neededBy.HasValue
                ? neededBy.Value.ToDateTime(TimeOnly.MaxValue)
                : createdAt.AddDays(DefaultExpiryDays);

        // GET: /Request/MyRequests
        public async Task<IActionResult> MyRequests()
        {
            var userId = CurrentUserId;

            var requests = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Where(r => r.UserID == userId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new RequestListViewModel
                {
                    RequestID = r.RequestID,
                    BloodTypeName = r.BloodType.BloodTypeName,
                    FacilityName = r.Facility.FacilityName,
                    RequiredQuantity = r.RequiredQuantity,
                    QuantityUnit = r.QuantityUnit,
                    NeededByDate = r.NeededByDate,
                    RequestStatus = r.RequestStatus,
                    CreatedAt = r.CreatedAt,
                    ExpiresAt = r.ExpiresAt,
                    InterestedCount = r.DonorResponses
                        .Count(d => d.ResponseStatus == DonorResponseStatus.Interested)
                })
                .ToListAsync();

            return View(requests);
        }

        // GET: /Request/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var userId = CurrentUserId;

            var vm = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Where(r => r.RequestID == id && r.UserID == userId)
                .Select(r => new RequestDetailsViewModel
                {
                    RequestID = r.RequestID,
                    BloodTypeName = r.BloodType.BloodTypeName,
                    FacilityName = r.Facility.FacilityName,
                    FacilityAddress = r.Facility.Address,
                    RequiredQuantity = r.RequiredQuantity,
                    QuantityUnit = r.QuantityUnit,
                    NeededByDate = r.NeededByDate,
                    Description = r.Description,
                    RequestStatus = r.RequestStatus,
                    CreatedAt = r.CreatedAt,
                    UpdatedAt = r.UpdatedAt,
                    ExpiresAt = r.ExpiresAt,
                    Responses = r.DonorResponses
                        .OrderByDescending(d => d.CreatedAt)
                        .Select(d => new DonorResponseViewModel
                        {
                            ResponseID = d.ResponseID,
                            // Donors stay anonymous to the requester: no personal data is shown (BR-47, FR-76)
                            DonorName = "Donor #" + d.ResponseID,
                            ResponseStatus = d.ResponseStatus,
                            CreatedAt = d.CreatedAt,
                            UpdatedAt = d.UpdatedAt
                        }).ToList()
                })
                .FirstOrDefaultAsync();

            // Not found OR not the owner -> same 404, so other people's requests are not revealed
            if (vm == null) return NotFound();

            vm.CanEdit = IsEditable(vm.RequestStatus);
            vm.CanCancel = IsCancellable(vm.RequestStatus);
            return View(vm);
        }

        // GET: /Request/Create
        public async Task<IActionResult> Create()
        {
            var vm = new RequestCreateViewModel { QuantityUnit = "bags" };
            await FillCreateListsAsync(vm);
            return View(vm);
        }

        // POST: /Request/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RequestCreateViewModel vm)
        {
            if (vm.NeededByDate.HasValue && vm.NeededByDate.Value < DateOnly.FromDateTime(DateTime.UtcNow))
                ModelState.AddModelError(nameof(vm.NeededByDate), "The needed-by date cannot be in the past.");

            if (!await _context.BloodTypes.AnyAsync(b => b.BloodTypeID == vm.BloodTypeID))
                ModelState.AddModelError(nameof(vm.BloodTypeID), "Invalid blood type.");

            if (!await _context.MedicalFacilities.AnyAsync(f =>
                    f.FacilityID == vm.FacilityID && f.FacilityStatus == FacilityStatus.Active))
                ModelState.AddModelError(nameof(vm.FacilityID), "Invalid medical facility.");

            if (ModelState.IsValid)
            {
                var userId = CurrentUserId;
                var open = _context.IndividualBloodRequests.Where(r => r.UserID == userId &&
                    (r.RequestStatus == IndividualRequestStatus.Active || r.RequestStatus == IndividualRequestStatus.Pending
                     || r.RequestStatus == IndividualRequestStatus.PartiallyFulfilled));
                if (await open.CountAsync() >= MaxActiveRequests)
                    ModelState.AddModelError("", $"You can have at most {MaxActiveRequests} active requests. Cancel or complete one first.");
                else if (await open.AnyAsync(r => r.BloodTypeID == vm.BloodTypeID && r.FacilityID == vm.FacilityID))
                    ModelState.AddModelError("", "You already have an active request for this blood type at this facility (possible duplicate).");
            }

            if (!ModelState.IsValid)
            {
                await FillCreateListsAsync(vm);
                return View(vm);
            }

            var now = DateTime.UtcNow;
            var request = new IndividualBloodRequest
            {
                UserID = CurrentUserId,
                BloodTypeID = vm.BloodTypeID,
                FacilityID = vm.FacilityID,
                RequiredQuantity = vm.RequiredQuantity,
                QuantityUnit = vm.QuantityUnit.Trim(),
                NeededByDate = vm.NeededByDate,
                Description = vm.Description?.Trim(),
                RequestStatus = IndividualRequestStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
                ExpiresAt = CalculateExpiry(vm.NeededByDate, now)
            };

            _context.IndividualBloodRequests.Add(request);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Your blood request was created.";
            return RedirectToAction(nameof(Details), new { id = request.RequestID });
        }

        // GET: /Request/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var userId = CurrentUserId;

            var request = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Include(r => r.BloodType)
                .FirstOrDefaultAsync(r => r.RequestID == id && r.UserID == userId);

            if (request == null) return NotFound();

            if (!IsEditable(request.RequestStatus))
            {
                TempData["Error"] = "This request can no longer be edited.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var vm = new RequestEditViewModel
            {
                RequestID = request.RequestID,
                BloodTypeName = request.BloodType.BloodTypeName,
                FacilityID = request.FacilityID,
                RequiredQuantity = request.RequiredQuantity,
                QuantityUnit = request.QuantityUnit,
                NeededByDate = request.NeededByDate,
                Description = request.Description
            };
            vm.Facilities = await GetFacilityItemsAsync();
            return View(vm);
        }

        // POST: /Request/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, RequestEditViewModel vm)
        {
            if (id != vm.RequestID) return BadRequest();

            var userId = CurrentUserId;

            var request = await _context.IndividualBloodRequests
                .Include(r => r.BloodType)
                .FirstOrDefaultAsync(r => r.RequestID == id && r.UserID == userId);

            if (request == null) return NotFound();

            if (!IsEditable(request.RequestStatus))
            {
                TempData["Error"] = "This request can no longer be edited.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (vm.NeededByDate.HasValue && vm.NeededByDate.Value < DateOnly.FromDateTime(DateTime.UtcNow))
                ModelState.AddModelError(nameof(vm.NeededByDate), "The needed-by date cannot be in the past.");

            if (!await _context.MedicalFacilities.AnyAsync(f =>
                    f.FacilityID == vm.FacilityID && f.FacilityStatus == FacilityStatus.Active))
                ModelState.AddModelError(nameof(vm.FacilityID), "Invalid medical facility.");

            if (!ModelState.IsValid)
            {
                vm.BloodTypeName = request.BloodType.BloodTypeName;
                vm.Facilities = await GetFacilityItemsAsync();
                return View(vm);
            }

            request.FacilityID = vm.FacilityID;
            request.RequiredQuantity = vm.RequiredQuantity;
            request.QuantityUnit = vm.QuantityUnit.Trim();
            request.NeededByDate = vm.NeededByDate;
            request.Description = vm.Description?.Trim();
            request.ExpiresAt = CalculateExpiry(vm.NeededByDate, request.CreatedAt);
            request.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Your request was updated.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: /Request/SetProgress/5 - the requester tracks how much of the need is covered
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetProgress(int id, IndividualRequestStatus status)
        {
            if (status != IndividualRequestStatus.PartiallyFulfilled && status != IndividualRequestStatus.Fulfilled)
                return BadRequest();
            var request = await _context.IndividualBloodRequests
                .FirstOrDefaultAsync(r => r.RequestID == id && r.UserID == CurrentUserId);
            if (request == null) return NotFound();
            if (request.RequestStatus != IndividualRequestStatus.Active && request.RequestStatus != IndividualRequestStatus.PartiallyFulfilled)
            {
                TempData["Error"] = "This request is not open any more.";
                return RedirectToAction(nameof(Details), new { id });
            }
            request.RequestStatus = status;
            request.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            TempData["Success"] = "Request status updated.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: /Request/Cancel/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var userId = CurrentUserId;

            var request = await _context.IndividualBloodRequests
                .Include(r => r.DonorResponses)
                    .ThenInclude(d => d.DonorProfile)
                        .ThenInclude(p => p.User)  // navigation to ApplicationUser (Person 1's model)
                .FirstOrDefaultAsync(r => r.RequestID == id && r.UserID == userId);

            if (request == null) return NotFound();

            if (!IsCancellable(request.RequestStatus))
            {
                TempData["Error"] = "This request can no longer be cancelled.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var now = DateTime.UtcNow;
            request.RequestStatus = IndividualRequestStatus.Cancelled;
            request.UpdatedAt = now;

            // Tell every donor who was interested
            var donorUserIds = request.DonorResponses
                .Where(d => d.ResponseStatus == DonorResponseStatus.Interested)
                .Select(d => d.DonorProfile.UserID)
                .Distinct();

            foreach (var donorUserId in donorUserIds)
            {
                _context.Notifications.Add(new Notification
                {
                    UserID = donorUserId,
                    Title = "A blood request was cancelled",
                    Message = $"Request #{request.RequestID}, which you showed interest in, was cancelled by the requester.",
                    NotificationType = "RequestCancelled",
                    IsRead = false,
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "The request was cancelled.";
            return RedirectToAction(nameof(MyRequests));
        }

        // ---------- helpers ----------

        private async Task FillCreateListsAsync(RequestCreateViewModel vm)
        {
            vm.BloodTypes = await _context.BloodTypes
                .AsNoTracking()
                .OrderBy(b => b.BloodTypeName)
                .Select(b => new SelectListItem(b.BloodTypeName, b.BloodTypeID.ToString()))
                .ToListAsync();

            vm.Facilities = await GetFacilityItemsAsync();
        }

        private async Task<List<SelectListItem>> GetFacilityItemsAsync()
        {
            return await _context.MedicalFacilities
                .AsNoTracking()
                .Where(f => f.FacilityStatus == FacilityStatus.Active)
                .OrderBy(f => f.FacilityName)
                .Select(f => new SelectListItem(f.FacilityName, f.FacilityID.ToString()))
                .ToListAsync();
        }
    }
}