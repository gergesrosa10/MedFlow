using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers;

// Organization approvals, facility directory and platform monitoring (FR-57, FR-58, FR-114..FR-119).
[Authorize(Roles = "Admin")]
public class AdminController(ApplicationDbContext db, UserManager<ApplicationUser> users, NotificationService notes) : Controller
{
    private int AdminId => int.Parse(users.GetUserId(User)!);

    public async Task<IActionResult> Approvals()
    {
        var vm = new ApprovalsViewModel
        {
            PendingApprovals = await db.Organizations.CountAsync(o => o.VerificationStatus == VerificationStatus.Pending),
            OpenReports = await db.Reports.CountAsync(r => r.ReportStatus == ReportStatus.Pending),
            Facilities = await db.MedicalFacilities.CountAsync(),
            Pending = await db.Organizations.AsNoTracking().Include(o => o.Facility).Where(o => o.VerificationStatus == VerificationStatus.Pending)
                .OrderBy(o => o.CreatedAt).ToListAsync(),
            Approved = await db.Organizations.AsNoTracking().Where(o => o.VerificationStatus == VerificationStatus.Approved)
                .OrderBy(o => o.OrganizationName).ToListAsync(),
            Reports = await db.Reports.AsNoTracking().Where(r => r.ReportStatus == ReportStatus.Pending)
                .OrderByDescending(r => r.CreatedAt).Take(5).ToListAsync(),
            Recent = await db.AdminActionLogs.AsNoTracking().OrderByDescending(l => l.CreatedAt).Take(8).ToListAsync()
        };
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, bool approve)
    {
        var org = await db.Organizations.Include(o => o.Facility).Include(o => o.OrganizationUsers).FirstOrDefaultAsync(o => o.OrganizationID == id);
        if (org == null) return NotFound();
        if (org.VerificationStatus != VerificationStatus.Pending) { TempData["Error"] = "This registration was already reviewed."; return RedirectToAction(nameof(Approvals)); }
        if (approve)
        {
            org.VerificationStatus = VerificationStatus.Approved;
            // FR-52: link the approved organization to its directory record
            org.Facility.IsRegisteredOnPlatform = true;
            org.Facility.Organization = org;
        }
        else org.VerificationStatus = VerificationStatus.Rejected;
        notes.ToOrganization(org.OrganizationID, approve ? "Registration approved" : "Registration rejected",
            approve ? "Your organization is approved. You can now manage inventory, requests and appointments." : "Your organization registration was rejected.", "OrganizationReview");
        notes.Log(AdminId, approve ? "Approved organization" : "Rejected organization", $"#{org.OrganizationID} {org.OrganizationName}");
        await db.SaveChangesAsync();
        TempData["Success"] = approve ? $"{org.OrganizationName} approved." : $"{org.OrganizationName} rejected.";
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetOrganizationStatus(int id, OrganizationStatus status)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org == null) return NotFound();
        org.OrganizationStatus = status;
        notes.Log(AdminId, status == OrganizationStatus.Suspended ? "Suspended organization" : "Reactivated organization", $"#{org.OrganizationID} {org.OrganizationName}");
        notes.ToOrganization(org.OrganizationID, status == OrganizationStatus.Suspended ? "Organization suspended" : "Organization reactivated",
            status == OrganizationStatus.Suspended ? "An administrator suspended your organization." : "An administrator reactivated your organization.", "OrganizationReview");
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Approvals));
    }

    // ----- Facility directory (FR-49, FR-118) -----
    public async Task<IActionResult> Facilities() =>
        View(await db.MedicalFacilities.AsNoTracking().OrderBy(f => f.Location).ThenBy(f => f.FacilityName).ToListAsync());

    [HttpGet] public IActionResult FacilityCreate() => View("FacilityForm", new FacilityFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FacilityCreate(FacilityFormViewModel m)
    {
        if (!ModelState.IsValid) return View("FacilityForm", m);
        var f = new MedicalFacility { FacilityName = m.FacilityName.Trim(), FacilityType = m.FacilityType, Address = m.Address.Trim(), Location = m.Location.Trim(),
            IsRegisteredOnPlatform = false, FacilityStatus = FacilityStatus.Active };
        db.MedicalFacilities.Add(f);
        notes.Log(AdminId, "Added facility", f.FacilityName);
        await db.SaveChangesAsync();
        TempData["Success"] = "Facility added.";
        return RedirectToAction(nameof(Facilities));
    }

    [HttpGet]
    public async Task<IActionResult> FacilityEdit(int id)
    {
        var f = await db.MedicalFacilities.AsNoTracking().FirstOrDefaultAsync(x => x.FacilityID == id);
        if (f == null) return NotFound();
        return View("FacilityForm", new FacilityFormViewModel { FacilityID = f.FacilityID, FacilityName = f.FacilityName, FacilityType = f.FacilityType, Address = f.Address, Location = f.Location });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FacilityEdit(int id, FacilityFormViewModel m)
    {
        var f = await db.MedicalFacilities.FindAsync(id);
        if (f == null) return NotFound();
        if (!ModelState.IsValid) { m.FacilityID = id; return View("FacilityForm", m); }
        f.FacilityName = m.FacilityName.Trim(); f.FacilityType = m.FacilityType; f.Address = m.Address.Trim(); f.Location = m.Location.Trim();
        notes.Log(AdminId, "Updated facility", f.FacilityName);
        await db.SaveChangesAsync();
        TempData["Success"] = "Facility updated.";
        return RedirectToAction(nameof(Facilities));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FacilityToggle(int id)
    {
        var f = await db.MedicalFacilities.FindAsync(id);
        if (f == null) return NotFound();
        f.FacilityStatus = f.FacilityStatus == FacilityStatus.Active ? FacilityStatus.Inactive : FacilityStatus.Active;
        notes.Log(AdminId, f.FacilityStatus == FacilityStatus.Active ? "Activated facility" : "Deactivated facility", f.FacilityName);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Facilities));
    }
}
