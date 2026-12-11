using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Org;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers;

[Authorize(Roles = "Organization")]
public class OrganizationController(ApplicationDbContext db, CurrentOrganization orgs, IConfiguration config) : Controller
{
    // GET /Organization/Dashboard (FR-59, FR-60, FR-68, FR-69)
    public async Task<IActionResult> Dashboard()
    {
        var org = await orgs.GetAsync(User);
        if (org == null) return View("Pending", (Organization?)null);
        if (org.VerificationStatus != VerificationStatus.Approved || org.OrganizationStatus != OrganizationStatus.Active)
            return View("Pending", org);

        var inv = await db.BloodInventories.AsNoTracking().Where(i => i.OrganizationID == org.OrganizationID)
            .Select(i => new { i.BloodType.BloodTypeName, i.AvailabilityStatus, i.AvailableQuantity, i.QuantityUnit }).ToListAsync();
        var vm = new DashboardViewModel
        {
            OrganizationName = org.OrganizationName,
            Available = inv.Count(i => i.AvailabilityStatus == AvailabilityStatus.Available),
            Limited = inv.Count(i => i.AvailabilityStatus == AvailabilityStatus.Limited),
            Unavailable = inv.Count(i => i.AvailabilityStatus == AvailabilityStatus.Unavailable),
            Threshold = config.GetValue("Inventory:LowStockThreshold", 10),
            LowStock = inv.Where(i => i.AvailabilityStatus != AvailabilityStatus.Available)
                .Select(i => (i.BloodTypeName, i.AvailabilityStatus.ToString(), i.AvailableQuantity, i.QuantityUnit)).ToList()
        };
        vm.Incoming = await OrgRequestController.IncomingAsync(db, org.OrganizationID, take: 5);
        return View(vm);
    }

    private static bool CanManage(OrganizationUser? ou) => ou is { OrganizationRole: "Owner" or "Admin" };

    private async Task<(Organization? org, bool allowed)> LoadAsync()
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return (null, false);
        var uid = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var ou = await db.OrganizationUsers.AsNoTracking().FirstOrDefaultAsync(x => x.OrganizationID == org.OrganizationID && x.UserID == uid);
        return (org, CanManage(ou));
    }

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var (org, allowed) = await LoadAsync();
        if (org == null) return RedirectToAction(nameof(Dashboard));
        ViewData["CanEdit"] = allowed;
        return View(new OrgProfileViewModel
        {
            OrganizationName = org.OrganizationName, Address = org.Address, Email = org.Email,
            LicenseNumber = org.LicenseNumber, Type = org.OrganizationType.ToString()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(OrgProfileViewModel m)
    {
        var (org, allowed) = await LoadAsync();
        if (org == null) return RedirectToAction(nameof(Dashboard));
        if (!allowed) return Forbid();
        ViewData["CanEdit"] = true;
        if (!ModelState.IsValid) return View(m);
        var tracked = await db.Organizations.Include(o => o.Facility).FirstAsync(o => o.OrganizationID == org.OrganizationID);
        tracked.OrganizationName = m.OrganizationName.Trim();
        tracked.Address = m.Address.Trim();
        tracked.Facility.FacilityName = tracked.OrganizationName;
        tracked.Facility.Address = tracked.Address;
        await db.SaveChangesAsync();
        TempData["Success"] = "Organization profile saved.";
        return RedirectToAction(nameof(Profile));
    }

    // Public visibility settings (FR-70, FR-73..FR-75)
    [HttpGet]
    public async Task<IActionResult> PublicSettings()
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction(nameof(Dashboard));
        var s = await db.HospitalPublicSettings.AsNoTracking().FirstOrDefaultAsync(x => x.OrganizationID == org.OrganizationID);
        return View(new PublicSettingsViewModel
        {
            ShowOrganizationName = s?.ShowOrganizationName ?? true, ShowLocation = s?.ShowLocation ?? true,
            ShowBloodTypes = s?.ShowBloodTypes ?? true, ShowExactQuantities = s?.ShowExactQuantities ?? false,
            ShowAvailabilityStatus = s?.ShowAvailabilityStatus ?? true, ShowAppointmentAvailability = s?.ShowAppointmentAvailability ?? true
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PublicSettings(PublicSettingsViewModel m)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction(nameof(Dashboard));
        var s = await db.HospitalPublicSettings.FirstOrDefaultAsync(x => x.OrganizationID == org.OrganizationID);
        if (s == null) { s = new HospitalPublicSettings { OrganizationID = org.OrganizationID }; db.Add(s); }
        s.ShowOrganizationName = m.ShowOrganizationName; s.ShowLocation = m.ShowLocation; s.ShowBloodTypes = m.ShowBloodTypes;
        s.ShowExactQuantities = m.ShowExactQuantities; s.ShowAvailabilityStatus = m.ShowAvailabilityStatus;
        s.ShowAppointmentAvailability = m.ShowAppointmentAvailability; s.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();   // internal inventory records are never touched (BR-36, FR-71)
        TempData["Success"] = "Public visibility saved. Your internal inventory was not changed.";
        return RedirectToAction(nameof(PublicSettings));
    }
}
