using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Org;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers;

// Organization-to-organization requests. Separate from individual requests (BR-32).
[Authorize(Roles = "Organization")]
public class OrgRequestController(ApplicationDbContext db, CurrentOrganization orgs, NotificationService notes) : Controller
{
    private static bool IsOpen(OrganizationRequestStatus s) => s is OrganizationRequestStatus.Active or OrganizationRequestStatus.PartiallyFulfilled;

    // Open requests from other organizations, with my own response if any.
    public static async Task<List<IncomingRequestViewModel>> IncomingAsync(ApplicationDbContext db, int orgId, int take = 0)
    {
        var now = DateTime.UtcNow;
        var q = db.OrganizationBloodRequests.AsNoTracking()
            .Where(r => r.OrganizationID != orgId && r.ExpiresAt > now &&
                (r.RequestStatus == OrganizationRequestStatus.Active || r.RequestStatus == OrganizationRequestStatus.PartiallyFulfilled))
            .Where(r => r.Organization.VerificationStatus == VerificationStatus.Approved)
            .OrderByDescending(r => r.CreatedAt);
        return await Project(db, q.Take(take > 0 ? take : int.MaxValue), orgId).ToListAsync();
    }

    private static IQueryable<IncomingRequestViewModel> Project(ApplicationDbContext db, IQueryable<OrganizationBloodRequest> q, int orgId) =>
        q.Select(r => new IncomingRequestViewModel
        {
            OrganizationRequestID = r.OrganizationRequestID, BloodType = r.BloodType.BloodTypeName,
            RequiredQuantity = r.RequiredQuantity, Unit = r.QuantityUnit, FromOrganization = r.Organization.OrganizationName,
            Status = r.RequestStatus, CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt, Description = r.Description,
            AcceptedQuantity = db.OrganizationResponses.Where(x => x.OrganizationRequestID == r.OrganizationRequestID && x.ResponseStatus == OrganizationResponseStatus.Accepted)
                .Sum(x => (int?)x.OfferedQuantity) ?? 0,
            MyResponse = db.OrganizationResponses.Where(x => x.OrganizationRequestID == r.OrganizationRequestID && x.RespondingOrganizationID == orgId)
                .OrderByDescending(x => x.CreatedAt).Select(x => (OrganizationResponseStatus?)x.ResponseStatus).FirstOrDefault(),
            MyResponseId = db.OrganizationResponses.Where(x => x.OrganizationRequestID == r.OrganizationRequestID && x.RespondingOrganizationID == orgId)
                .OrderByDescending(x => x.CreatedAt).Select(x => (int?)x.OrganizationResponseID).FirstOrDefault(),
            MyOffer = db.OrganizationResponses.Where(x => x.OrganizationRequestID == r.OrganizationRequestID && x.RespondingOrganizationID == orgId)
                .OrderByDescending(x => x.CreatedAt).Select(x => (int?)x.OfferedQuantity).FirstOrDefault()
        });

    // FR-85: everything here needs an approved, active organization.
    private async Task<Organization?> ApprovedAsync() => await orgs.GetApprovedAsync(User);
    private IActionResult Locked() => RedirectToAction("Dashboard", "Organization");

    public async Task<IActionResult> Index()
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var mine = await Project(db, db.OrganizationBloodRequests.AsNoTracking().Where(r => r.OrganizationID == org.OrganizationID)
            .OrderByDescending(r => r.CreatedAt), org.OrganizationID).ToListAsync();
        var ids = mine.Select(m => m.OrganizationRequestID).ToList();
        var counts = await db.OrganizationResponses.Where(r => ids.Contains(r.OrganizationRequestID) && r.ResponseStatus == OrganizationResponseStatus.Pending)
            .GroupBy(r => r.OrganizationRequestID).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return View(new OrgRequestIndexViewModel
        {
            Mine = mine, Incoming = await IncomingAsync(db, org.OrganizationID), ResponseCounts = counts
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (await ApprovedAsync() == null) return Locked();
        return View(await Fill(new OrgRequestCreateViewModel()));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrgRequestCreateViewModel vm)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        if (!await db.BloodTypes.AnyAsync(b => b.BloodTypeID == vm.BloodTypeID))
            ModelState.AddModelError(nameof(vm.BloodTypeID), "Invalid blood type.");
        if (!ModelState.IsValid) return View(await Fill(vm));
        var now = DateTime.UtcNow;
        var request = new OrganizationBloodRequest
        {
            OrganizationID = org.OrganizationID, BloodTypeID = vm.BloodTypeID, RequiredQuantity = vm.RequiredQuantity,
            QuantityUnit = vm.QuantityUnit.Trim(), Description = vm.Description?.Trim(), RequestStatus = OrganizationRequestStatus.Active,
            CreatedAt = now, UpdatedAt = now, ExpiresAt = now.AddDays(vm.ValidDays)
        };
        db.OrganizationBloodRequests.Add(request);
        var bt = await db.BloodTypes.Where(b => b.BloodTypeID == vm.BloodTypeID).Select(b => b.BloodTypeName).FirstAsync();
        // FR-109: tell the other approved organizations
        var others = await db.Organizations.Where(o => o.OrganizationID != org.OrganizationID && o.VerificationStatus == VerificationStatus.Approved
            && o.OrganizationStatus == OrganizationStatus.Active).Select(o => o.OrganizationID).ToListAsync();
        foreach (var id in others)
            notes.ToOrganization(id, "New blood request", $"{org.OrganizationName} needs {vm.RequiredQuantity} {vm.QuantityUnit} of {bt}.", "OrgRequest");
        await db.SaveChangesAsync();
        TempData["Success"] = "Request published to other approved organizations.";
        return RedirectToAction(nameof(Details), new { id = request.OrganizationRequestID });
    }

    public async Task<IActionResult> Details(int id)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var r = await db.OrganizationBloodRequests.AsNoTracking().Include(x => x.BloodType).Include(x => x.Organization)
            .FirstOrDefaultAsync(x => x.OrganizationRequestID == id);
        if (r == null || r.Organization.VerificationStatus != VerificationStatus.Approved) return NotFound();

        var responses = await db.OrganizationResponses.AsNoTracking().Where(x => x.OrganizationRequestID == id)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new OrgRequestResponseRow
            {
                ResponseID = x.OrganizationResponseID, Organization = x.RespondingOrganization.OrganizationName,
                OfferedQuantity = x.OfferedQuantity, Unit = x.QuantityUnit, Status = x.ResponseStatus, CreatedAt = x.CreatedAt,
            }).ToListAsync();
        var isOwner = r.OrganizationID == org.OrganizationID;
        var mineIds = await db.OrganizationResponses.Where(x => x.OrganizationRequestID == id && x.RespondingOrganizationID == org.OrganizationID)
            .OrderByDescending(x => x.CreatedAt).Select(x => x.OrganizationResponseID).FirstOrDefaultAsync();
        return View(new OrgRequestDetailsViewModel
        {
            OrganizationRequestID = id, BloodType = r.BloodType.BloodTypeName, RequiredQuantity = r.RequiredQuantity,
            AcceptedQuantity = responses.Where(x => x.Status == OrganizationResponseStatus.Accepted).Sum(x => x.OfferedQuantity),
            Unit = r.QuantityUnit, FromOrganization = r.Organization.OrganizationName, Description = r.Description,
            Status = r.RequestStatus, CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt, IsOwner = isOwner,
            // Only the owner sees every response; others only see their own (BR-34, NFR-08).
            Responses = isOwner ? responses : new(),
            MyResponse = isOwner ? null : responses.FirstOrDefault(x => x.ResponseID == mineIds)
        });
    }

    // FR-80, FR-85, BR-30
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int id, int offeredQuantity)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var r = await db.OrganizationBloodRequests.Include(x => x.BloodType).FirstOrDefaultAsync(x => x.OrganizationRequestID == id);
        if (r == null) return NotFound();
        if (r.OrganizationID == org.OrganizationID) return Forbid();
        if (!IsOpen(r.RequestStatus) || r.ExpiresAt <= DateTime.UtcNow) { TempData["Error"] = "This request is not open any more."; return RedirectToAction(nameof(Details), new { id }); }
        if (offeredQuantity < 1 || offeredQuantity > r.RequiredQuantity) { TempData["Error"] = $"Offer between 1 and {r.RequiredQuantity} {r.QuantityUnit}."; return RedirectToAction(nameof(Details), new { id }); }
        var existing = await db.OrganizationResponses.Where(x => x.OrganizationRequestID == id && x.RespondingOrganizationID == org.OrganizationID)
            .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync();
        if (existing != null && existing.ResponseStatus != OrganizationResponseStatus.Withdrawn)
        { TempData["Error"] = "You already responded to this request."; return RedirectToAction(nameof(Details), new { id }); }

        var now = DateTime.UtcNow;
        db.OrganizationResponses.Add(new OrganizationResponse
        {
            OrganizationRequestID = id, RespondingOrganizationID = org.OrganizationID, OfferedQuantity = offeredQuantity,
            QuantityUnit = r.QuantityUnit, ResponseStatus = OrganizationResponseStatus.Pending, CreatedAt = now, UpdatedAt = now
        });
        notes.ToOrganization(r.OrganizationID, "New response to your request",
            $"{org.OrganizationName} can provide {offeredQuantity} {r.QuantityUnit} of {r.BloodType.BloodTypeName}.", "OrgResponse");
        await db.SaveChangesAsync();
        TempData["Success"] = "Your response was sent. The requesting organization will review it.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(int responseId)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var resp = await db.OrganizationResponses.Include(x => x.OrganizationRequest).FirstOrDefaultAsync(x =>
            x.OrganizationResponseID == responseId && x.RespondingOrganizationID == org.OrganizationID);
        if (resp == null) return NotFound();
        if (resp.ResponseStatus != OrganizationResponseStatus.Pending) { TempData["Error"] = "Only pending responses can be withdrawn."; }
        else
        {
            resp.ResponseStatus = OrganizationResponseStatus.Withdrawn; resp.UpdatedAt = DateTime.UtcNow;
            notes.ToOrganization(resp.OrganizationRequest.OrganizationID, "Response withdrawn", $"{org.OrganizationName} withdrew its response.", "OrgResponse");
            await db.SaveChangesAsync();
            TempData["Success"] = "Response withdrawn.";
        }
        return RedirectToAction(nameof(Details), new { id = resp.OrganizationRequestID });
    }

    // FR-81, FR-83: accept or reject; fulfillment follows accepted quantities.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int responseId, bool accept)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var resp = await db.OrganizationResponses.Include(x => x.OrganizationRequest).ThenInclude(r => r.BloodType)
            .FirstOrDefaultAsync(x => x.OrganizationResponseID == responseId && x.OrganizationRequest.OrganizationID == org.OrganizationID);
        if (resp == null) return NotFound();
        var req = resp.OrganizationRequest;
        var id = req.OrganizationRequestID;
        if (resp.ResponseStatus != OrganizationResponseStatus.Pending) { TempData["Error"] = "This response was already handled."; return RedirectToAction(nameof(Details), new { id }); }

        if (accept)
        {
            if (!IsOpen(req.RequestStatus) || req.ExpiresAt <= DateTime.UtcNow) { TempData["Error"] = "This request is not open any more."; return RedirectToAction(nameof(Details), new { id }); }
            var accepted = await db.OrganizationResponses.Where(x => x.OrganizationRequestID == id && x.ResponseStatus == OrganizationResponseStatus.Accepted)
                .SumAsync(x => (int?)x.OfferedQuantity) ?? 0;
            if (accepted + resp.OfferedQuantity > req.RequiredQuantity)
            { TempData["Error"] = $"Accepting this offer would exceed the {req.RequiredQuantity} {req.QuantityUnit} needed."; return RedirectToAction(nameof(Details), new { id }); }
            resp.ResponseStatus = OrganizationResponseStatus.Accepted;
            accepted += resp.OfferedQuantity;
            req.RequestStatus = accepted >= req.RequiredQuantity ? OrganizationRequestStatus.Fulfilled : OrganizationRequestStatus.PartiallyFulfilled;
        }
        else resp.ResponseStatus = OrganizationResponseStatus.Rejected;
        resp.UpdatedAt = DateTime.UtcNow; req.UpdatedAt = resp.UpdatedAt;
        notes.ToOrganization(resp.RespondingOrganizationID, accept ? "Your offer was accepted" : "Your offer was declined",
            $"{org.OrganizationName} {(accept ? "accepted" : "declined")} your offer of {resp.OfferedQuantity} {resp.QuantityUnit} of {req.BloodType.BloodTypeName}. " +
            (accept ? "Coordinate the transfer through your medical and regulatory procedures." : ""), "OrgResponse");
        await db.SaveChangesAsync();
        TempData["Success"] = accept ? "Offer accepted." : "Offer declined.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var org = await ApprovedAsync();
        if (org == null) return Locked();
        var r = await db.OrganizationBloodRequests.Include(x => x.BloodType).FirstOrDefaultAsync(x => x.OrganizationRequestID == id && x.OrganizationID == org.OrganizationID);
        if (r == null) return NotFound();
        if (!IsOpen(r.RequestStatus)) { TempData["Error"] = "This request can no longer be cancelled."; return RedirectToAction(nameof(Details), new { id }); }
        r.RequestStatus = OrganizationRequestStatus.Cancelled; r.UpdatedAt = DateTime.UtcNow;
        var responders = await db.OrganizationResponses.Where(x => x.OrganizationRequestID == id &&
            (x.ResponseStatus == OrganizationResponseStatus.Pending || x.ResponseStatus == OrganizationResponseStatus.Accepted))
            .Select(x => x.RespondingOrganizationID).Distinct().ToListAsync();
        foreach (var o in responders) notes.ToOrganization(o, "Request cancelled", $"{org.OrganizationName} cancelled its request for {r.BloodType.BloodTypeName}.", "OrgRequest");
        await db.SaveChangesAsync();
        TempData["Success"] = "Request cancelled.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<OrgRequestCreateViewModel> Fill(OrgRequestCreateViewModel vm)
    {
        vm.BloodTypes = await db.BloodTypes.AsNoTracking().OrderBy(b => b.BloodTypeID)
            .Select(b => new SelectListItem(b.BloodTypeName, b.BloodTypeID.ToString())).ToListAsync();
        return vm;
    }
}
