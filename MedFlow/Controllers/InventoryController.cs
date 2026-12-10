using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize]
    public class InventoryController : Controller
    {
        private readonly ApplicationDbContext _context;

        // Quantity below this number is shown as "Limited"
        private const int LimitedThreshold = 10;

        public InventoryController(ApplicationDbContext context)
        {
            _context = context;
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

        private static AvailabilityStatus CalculateStatus(int quantity)
        {
            if (quantity <= 0) return AvailabilityStatus.Unavailable;
            if (quantity < LimitedThreshold) return AvailabilityStatus.Limited;
            return AvailabilityStatus.Available;
        }

        private async Task<List<SelectListItem>> LoadBloodTypesAsync()
        {
            return await _context.BloodTypes
                .AsNoTracking()
                .OrderBy(b => b.BloodTypeName)
                .Select(b => new SelectListItem(b.BloodTypeName, b.BloodTypeID.ToString()))
                .ToListAsync();
        }

        // GET: /Inventory
        public async Task<IActionResult> Index()
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return View("NoOrganization");

            var items = await _context.BloodInventories
                .AsNoTracking()
                .Where(i => i.OrganizationID == orgId)
                .OrderBy(i => i.BloodType.BloodTypeName)
                .Select(i => new InventoryListViewModel
                {
                    InventoryID = i.InventoryID,
                    BloodTypeName = i.BloodType.BloodTypeName,
                    AvailableQuantity = i.AvailableQuantity,
                    QuantityUnit = i.QuantityUnit,
                    AvailabilityStatus = i.AvailabilityStatus,
                    LastUpdatedAt = i.LastUpdatedAt
                })
                .ToListAsync();

            return View(items);
        }

        // GET: /Inventory/Create
        public async Task<IActionResult> Create()
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return View("NoOrganization");

            var vm = new InventoryFormViewModel
            {
                BloodTypes = await LoadBloodTypesAsync()
            };
            return View(vm);
        }

        // POST: /Inventory/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(InventoryFormViewModel vm)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return View("NoOrganization");

            // One inventory record per blood type for each organization
            if (vm.BloodTypeID.HasValue)
            {
                var exists = await _context.BloodInventories
                    .AnyAsync(i => i.OrganizationID == orgId && i.BloodTypeID == vm.BloodTypeID.Value);
                if (exists)
                    ModelState.AddModelError(nameof(vm.BloodTypeID),
                        "This blood type already exists in your inventory. Edit it instead.");
            }

            if (!ModelState.IsValid)
            {
                vm.BloodTypes = await LoadBloodTypesAsync();
                return View(vm);
            }

            var inventory = new BloodInventory
            {
                OrganizationID = orgId.Value,
                BloodTypeID = vm.BloodTypeID!.Value,
                AvailableQuantity = vm.AvailableQuantity!.Value,
                QuantityUnit = vm.QuantityUnit.Trim(),
                AvailabilityStatus = CalculateStatus(vm.AvailableQuantity.Value),
                LastUpdatedAt = DateTime.UtcNow
            };

            _context.BloodInventories.Add(inventory);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Blood type added to your inventory.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Inventory/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return View("NoOrganization");

            // Only records of MY organization can be opened
            var vm = await _context.BloodInventories
                .AsNoTracking()
                .Where(i => i.InventoryID == id && i.OrganizationID == orgId)
                .Select(i => new InventoryFormViewModel
                {
                    InventoryID = i.InventoryID,
                    BloodTypeID = i.BloodTypeID,
                    BloodTypeName = i.BloodType.BloodTypeName,
                    AvailableQuantity = i.AvailableQuantity,
                    QuantityUnit = i.QuantityUnit
                })
                .FirstOrDefaultAsync();

            if (vm == null) return NotFound();
            return View(vm);
        }

        // POST: /Inventory/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, InventoryFormViewModel vm)
        {
            if (id != vm.InventoryID) return BadRequest();

            var orgId = await GetMyOrganizationIdAsync();
            if (orgId == null) return View("NoOrganization");

            var inventory = await _context.BloodInventories
                .Include(i => i.BloodType)
                .FirstOrDefaultAsync(i => i.InventoryID == id && i.OrganizationID == orgId);

            if (inventory == null) return NotFound();

            if (!ModelState.IsValid)
            {
                vm.BloodTypeName = inventory.BloodType.BloodTypeName;
                return View(vm);
            }

            // The blood type cannot be changed, only the quantity and unit
            inventory.AvailableQuantity = vm.AvailableQuantity!.Value;
            inventory.QuantityUnit = vm.QuantityUnit.Trim();
            inventory.AvailabilityStatus = CalculateStatus(vm.AvailableQuantity.Value);
            inventory.LastUpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Message"] = "Inventory updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}