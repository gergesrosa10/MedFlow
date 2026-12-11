using System.Diagnostics;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Home;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers
{
    public class HomeController(ApplicationDbContext db, IConfiguration config) : Controller
    {
        private int StaleDays => config.GetValue("Inventory:StaleAfterDays", 7);

        // Find blood: search publicly visible availability (FR-40..FR-47)
        public async Task<IActionResult> Index(int? bloodTypeId, string? location)
        {
            if (User.IsInRole("Admin")) return RedirectToAction("Approvals", "Admin");
            if (User.IsInRole("Organization")) return RedirectToAction("Dashboard", "Organization");

            var vm = new SearchViewModel
            {
                BloodTypeID = bloodTypeId, Location = location?.Trim(), StaleDays = StaleDays,
                Searched = bloodTypeId.HasValue || !string.IsNullOrWhiteSpace(location),
                BloodTypes = await db.BloodTypes.AsNoTracking().OrderBy(b => b.BloodTypeID)
                    .Select(b => new SelectListItem(b.BloodTypeName, b.BloodTypeID.ToString())).ToListAsync()
            };
            vm.Results = await BuildResultsAsync(bloodTypeId, vm.Location, null);

            if (!string.IsNullOrWhiteSpace(vm.Location))
            {
                var loc = vm.Location;
                vm.External = await db.MedicalFacilities.AsNoTracking()
                    .Where(f => !f.IsRegisteredOnPlatform && f.FacilityStatus == FacilityStatus.Active
                        && (f.Location.Contains(loc) || f.FacilityName.Contains(loc)))
                    .OrderBy(f => f.FacilityName)
                    .Select(f => new ExternalFacilityViewModel { Name = f.FacilityName, Location = f.Location, Address = f.Address })
                    .ToListAsync();
            }
            return View(vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var result = (await BuildResultsAsync(null, null, id)).FirstOrDefault();
            if (result == null) return NotFound();
            ViewData["StaleDays"] = StaleDays;
            return View(result);
        }

        private async Task<List<SearchResultViewModel>> BuildResultsAsync(int? bloodTypeId, string? location, int? onlyOrg)
        {
            var staleCutoff = DateTime.UtcNow.AddDays(-StaleDays);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            var orgs = await db.Organizations.AsNoTracking()
                .Where(o => o.VerificationStatus == VerificationStatus.Approved && o.OrganizationStatus == OrganizationStatus.Active
                    && (onlyOrg == null || o.OrganizationID == onlyOrg))
                .Select(o => new
                {
                    o.OrganizationID, o.OrganizationName, o.OrganizationType, o.Address, City = o.Facility.Location,
                    Settings = db.HospitalPublicSettings.FirstOrDefault(s => s.OrganizationID == o.OrganizationID),
                    Items = db.BloodInventories.Where(i => i.OrganizationID == o.OrganizationID)
                        .Select(i => new { i.BloodTypeID, i.BloodType.BloodTypeName, i.AvailableQuantity, i.QuantityUnit, i.AvailabilityStatus, i.LastUpdatedAt }).ToList(),
                    Slots = db.AppointmentSlots.Count(s => s.OrganizationID == o.OrganizationID && s.SlotStatus == SlotStatus.Available
                        && s.AvailableCapacity > 0 && s.AppointmentDate >= today)
                })
                .ToListAsync();

            var list = new List<SearchResultViewModel>();
            foreach (var o in orgs)
            {
                var s = o.Settings;
                // An organization without settings shows nothing: privacy by default (BR-35).
                if (s == null) continue;
                var showName = s.ShowOrganizationName;
                var showLoc = s.ShowLocation;

                if (!string.IsNullOrWhiteSpace(location))
                {
                    var hit = (showName && o.OrganizationName.Contains(location, StringComparison.OrdinalIgnoreCase))
                           || (showLoc && (o.City.Contains(location, StringComparison.OrdinalIgnoreCase)
                                        || o.Address.Contains(location, StringComparison.OrdinalIgnoreCase)));
                    if (!hit) continue;
                }

                var lines = new List<AvailabilityLine>();
                if (s.ShowBloodTypes)
                {
                    foreach (var i in o.Items!.Where(i => bloodTypeId == null || i.BloodTypeID == bloodTypeId).OrderBy(i => i.BloodTypeName))
                    {
                        var stale = i.LastUpdatedAt < staleCutoff;
                        lines.Add(new AvailabilityLine
                        {
                            BloodType = i.BloodTypeName, UpdatedAt = i.LastUpdatedAt, Stale = stale,
                            Status = s.ShowAvailabilityStatus ? i.AvailabilityStatus.ToString() : null,
                            Quantity = s.ShowExactQuantities ? i.AvailableQuantity : null, Unit = i.QuantityUnit
                        });
                    }
                }
                if (bloodTypeId != null && lines.Count == 0) continue;

                list.Add(new SearchResultViewModel
                {
                    OrganizationID = o.OrganizationID,
                    Name = showName ? o.OrganizationName : "Participating facility",
                    Location = showLoc ? o.City : null,
                    Type = o.OrganizationType == OrganizationType.Hospital ? "Hospital" : "Blood bank",
                    Lines = lines,
                    OpenSlots = s.ShowAppointmentAvailability ? o.Slots : null
                });
            }
            return list;
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() =>
            View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
