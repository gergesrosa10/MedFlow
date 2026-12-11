using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Visibility;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize]
    public class VisibilityController : Controller
    {
        private readonly ApplicationDbContext _context;

        // What is shown while an organization has not saved any settings yet.
        // The SRS does not define these defaults, so they live in one place.
        // AppointmentController uses the same values when no settings row exists.
        public const bool DefaultShowOrganizationName = true;
        public const bool DefaultShowLocation = true;
        public const bool DefaultShowBloodTypes = true;
        public const bool DefaultShowExactQuantities = false;
        public const bool DefaultShowAvailabilityStatus = true;
        public const bool DefaultShowAppointmentAvailability = true;

        public VisibilityController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Shared view Views/Shared/NoOrganization.cshtml (the controller's own folder is searched first,
        // so another controller with its own NoOrganization view, like Inventory, is not affected)
        private IActionResult NoOrganizationResult()
        {
            ViewData["Purpose"] = "manage public visibility settings";
            return View("NoOrganization");
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        private record OrgInfo(int OrganizationId, string Name);

        // The logged-in user's APPROVED and ACTIVE organization (same rule as InventoryController).
        private async Task<OrgInfo?> GetMyOrganizationAsync()
        {
            var userId = CurrentUserId;

            return await _context.OrganizationUsers
                .AsNoTracking()
                .Where(ou => ou.UserID == userId
                          && ou.Organization.VerificationStatus == VerificationStatus.Approved
                          && ou.Organization.OrganizationStatus == OrganizationStatus.Active)
                .Select(ou => new OrgInfo(ou.OrganizationID, ou.Organization.OrganizationName))
                .FirstOrDefaultAsync();
        }

        // GET: /Visibility/Edit
        public async Task<IActionResult> Edit()
        {
            var org = await GetMyOrganizationAsync();
            if (org == null) return NoOrganizationResult();

            var settings = await _context.HospitalPublicSettings
                .AsNoTracking()
                .Where(h => h.OrganizationID == org.OrganizationId)
                .OrderBy(h => h.SettingID)
                .FirstOrDefaultAsync();

            var vm = settings == null
                ? new VisibilitySettingsViewModel
                {
                    HasSavedSettings = false,
                    ShowOrganizationName = DefaultShowOrganizationName,
                    ShowLocation = DefaultShowLocation,
                    ShowBloodTypes = DefaultShowBloodTypes,
                    ShowExactQuantities = DefaultShowExactQuantities,
                    ShowAvailabilityStatus = DefaultShowAvailabilityStatus,
                    ShowAppointmentAvailability = DefaultShowAppointmentAvailability
                }
                : new VisibilitySettingsViewModel
                {
                    HasSavedSettings = true,
                    UpdatedAt = settings.UpdatedAt,
                    ShowOrganizationName = settings.ShowOrganizationName,
                    ShowLocation = settings.ShowLocation,
                    ShowBloodTypes = settings.ShowBloodTypes,
                    ShowExactQuantities = settings.ShowExactQuantities,
                    ShowAvailabilityStatus = settings.ShowAvailabilityStatus,
                    ShowAppointmentAvailability = settings.ShowAppointmentAvailability
                };

            vm.OrganizationName = org.Name;
            return View(vm);
        }

        // POST: /Visibility/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(VisibilitySettingsViewModel vm)
        {
            var org = await GetMyOrganizationAsync();
            if (org == null) return NoOrganizationResult();

            // Only the settings row of MY organization is read or written.
            // Nothing else (inventory, organization data) is touched here.
            var settings = await _context.HospitalPublicSettings
                .Where(h => h.OrganizationID == org.OrganizationId)
                .OrderBy(h => h.SettingID)
                .FirstOrDefaultAsync();

            if (settings == null)
            {
                // HospitalPublicSettings.OrganizationID has no unique index,
                // so this is the only place that creates the row - once per organization.
                settings = new HospitalPublicSettings { OrganizationID = org.OrganizationId };
                _context.HospitalPublicSettings.Add(settings);
            }

            settings.ShowOrganizationName = vm.ShowOrganizationName;
            settings.ShowLocation = vm.ShowLocation;
            settings.ShowBloodTypes = vm.ShowBloodTypes;
            settings.ShowExactQuantities = vm.ShowExactQuantities;
            settings.ShowAvailabilityStatus = vm.ShowAvailabilityStatus;
            settings.ShowAppointmentAvailability = vm.ShowAppointmentAvailability;
            settings.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Public visibility settings saved.";
            return RedirectToAction(nameof(Edit));
        }
    }
}
