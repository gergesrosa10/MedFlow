using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels;
using MedFlow.ViewModels.DonorResponse;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize(Roles = "Individual")]   // BR-08/BR-09: only individual donors respond to individual requests
    public class DonorResponseController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DonorResponseController(ApplicationDbContext context)
        {
            _context = context;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private record DonorInfo(int DonorProfileId, int BloodTypeId);

        // The only place that touches DonorProfile's navigation names (Person 1's model)
        private async Task<DonorInfo?> GetMyActiveDonorAsync()
        {
            var userId = CurrentUserId;
            return await _context.DonorProfiles
                .AsNoTracking()
                .Where(p => p.UserID == userId && p.DonorStatus == DonorStatus.Active)
                .Select(p => new DonorInfo(p.DonorProfileID, p.BloodtypeID))
                .FirstOrDefaultAsync();
        }

        // GET: /DonorResponse/AvailableRequests
        public async Task<IActionResult> AvailableRequests()
        {
            var myUserId = CurrentUserId;
            var profile = await _context.DonorProfiles.AsNoTracking()
                .Where(p => p.UserID == myUserId)
                .Select(p => new { p.DonorStatus, BloodType = p.Bloodtype.BloodTypeName })
                .FirstOrDefaultAsync();
            ViewData["HasProfile"] = profile != null;
            ViewData["DonorActive"] = profile?.DonorStatus == DonorStatus.Active;
            ViewData["DonorBloodType"] = profile?.BloodType;

            var donor = await GetMyActiveDonorAsync();
            if (donor == null) return View(new List<AvailableRequestViewModel>());

            var userId = CurrentUserId;
            var now = DateTime.UtcNow;
            var donorProfileId = donor.DonorProfileId;
            var bloodTypeId = donor.BloodTypeId;

            var list = await _context.IndividualBloodRequests
                .AsNoTracking()
                .Where(r => r.BloodTypeID == bloodTypeId
                         && r.UserID != userId
                         && (r.RequestStatus == IndividualRequestStatus.Active
                             || r.RequestStatus == IndividualRequestStatus.PartiallyFulfilled)
                         && r.ExpiresAt > now)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new AvailableRequestViewModel
                {
                    RequestID = r.RequestID,
                    BloodTypeName = r.BloodType.BloodTypeName,
                    FacilityName = r.Facility.FacilityName,
                    FacilityAddress = r.Facility.Address,
                    RequiredQuantity = r.RequiredQuantity,
                    QuantityUnit = r.QuantityUnit,
                    NeededByDate = r.NeededByDate,
                    Description = r.Description,
                    CreatedAt = r.CreatedAt,
                    ExpiresAt = r.ExpiresAt,
                    ResponseID = r.DonorResponses
                        .Where(d => d.DonorProfileID == donorProfileId)
                        .Select(d => (int?)d.ResponseID)
                        .FirstOrDefault(),
                    MyResponseStatus = r.DonorResponses
                        .Where(d => d.DonorProfileID == donorProfileId)
                        .Select(d => (DonorResponseStatus?)d.ResponseStatus)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return View(list);
        }

        // POST: /DonorResponse/Interested
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Interested(int requestId)
        {
            var donor = await GetMyActiveDonorAsync();
            if (donor == null)
            {
                TempData["Error"] = "You need an active donor profile to respond.";
                return RedirectToAction("Index", "DonorProfile");
            }

            var request = await _context.IndividualBloodRequests
                .Include(r => r.BloodType)
                .FirstOrDefaultAsync(r => r.RequestID == requestId);

            var now = DateTime.UtcNow;

            if (request == null
                || request.UserID == CurrentUserId
                || request.BloodTypeID != donor.BloodTypeId
                || request.ExpiresAt <= now
                || (request.RequestStatus != IndividualRequestStatus.Active
                    && request.RequestStatus != IndividualRequestStatus.PartiallyFulfilled))
            {
                TempData["Error"] = "You can't respond to this request.";
                return RedirectToAction(nameof(AvailableRequests));
            }

            var existing = await _context.DonorResponses
                .FirstOrDefaultAsync(d => d.RequestID == requestId && d.DonorProfileID == donor.DonorProfileId);

            if (existing != null && existing.ResponseStatus == DonorResponseStatus.Interested)
            {
                TempData["Error"] = "You already showed interest in this request.";
                return RedirectToAction(nameof(AvailableRequests));
            }

            if (existing != null)   // was Withdrawn -> interested again
            {
                existing.ResponseStatus = DonorResponseStatus.Interested;
                existing.UpdatedAt = now;
            }
            else
            {
                _context.DonorResponses.Add(new DonorResponse
                {
                    RequestID = requestId,
                    DonorProfileID = donor.DonorProfileId,
                    ResponseStatus = DonorResponseStatus.Interested,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            _context.Notifications.Add(new Notification
            {
                UserID = request.UserID,
                Title = "A donor is interested in your request",
                Message = $"A donor showed interest in your {request.BloodType.BloodTypeName} request #{request.RequestID}.",
                NotificationType = "DonorInterested",
                IsRead = false,
                CreatedAt = now
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thank you! The requester was notified.";
            return RedirectToAction(nameof(AvailableRequests));
        }

        // POST: /DonorResponse/Withdraw
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int responseId)
        {
            var userId = CurrentUserId;

            var response = await _context.DonorResponses
                .Include(d => d.Request)
                .FirstOrDefaultAsync(d => d.ResponseID == responseId && d.DonorProfile.UserID == userId);

            if (response == null) return NotFound();

            if (response.ResponseStatus != DonorResponseStatus.Interested)
            {
                TempData["Error"] = "This response was already withdrawn.";
                return RedirectToAction(nameof(AvailableRequests));
            }

            var now = DateTime.UtcNow;
            response.ResponseStatus = DonorResponseStatus.Withdrawn;
            response.UpdatedAt = now;

            _context.Notifications.Add(new Notification
            {
                UserID = response.Request.UserID,
                Title = "A donor withdrew",
                Message = $"A donor withdrew their interest in your request #{response.RequestID}.",
                NotificationType = "DonorWithdrew",
                IsRead = false,
                CreatedAt = now
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "You withdrew your response.";
            return RedirectToAction(nameof(AvailableRequests));
        }
    }
}