using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Inventory;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using MedFlow.Services;

namespace MedFlow.Controllers
{
    [Authorize(Roles = "Organization")]   // FR-72: only organization users manage inventory
    public class InventoryController : Controller
    {
        private readonly ApplicationDbContext _context;

        private readonly NotificationService _notes;
        private readonly int _limitedThreshold;

        public InventoryController(ApplicationDbContext context, NotificationService notes, IConfiguration config)
        {
            _context = context;
            _notes = notes;
            // Quantity below this number is shown as "Limited" (FR-69: configurable threshold)
            _limitedThreshold = config.GetValue("Inventory:LowStockThreshold", 10);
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

        private AvailabilityStatus CalculateStatus(int quantity)
        {
            if (quantity <= 0) return AvailabilityStatus.Unavailable;
            if (quantity < _limitedThreshold) return AvailabilityStatus.Limited;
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

        // FR-110: in-platform low-stock alert (one unread alert per blood type at a time)
        private async Task AlertIfLowAsync(int orgId, int bloodTypeId, AvailabilityStatus status, int quantity)
        {
            if (status == AvailabilityStatus.Available) return;
            var name = await _context.BloodTypes.Where(b => b.BloodTypeID == bloodTypeId).Select(b => b.BloodTypeName).FirstAsync();
            var title = $"{name} is {status}";
            var duplicate = await _context.Notifications.AnyAsync(n => n.OrganizationID == orgId && !n.IsRead && n.Title == title);
            if (!duplicate)
                _notes.ToOrganization(orgId, title, $"Stock of {name} is {quantity}, below the threshold of {_limitedThreshold}.", "LowStock");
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
            await AlertIfLowAsync(orgId.Value, vm.BloodTypeID.Value, inventory.AvailabilityStatus, inventory.AvailableQuantity);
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

            await AlertIfLowAsync(orgId.Value, inventory.BloodTypeID, inventory.AvailabilityStatus, inventory.AvailableQuantity);
            await _context.SaveChangesAsync();

            TempData["Message"] = "Inventory updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}