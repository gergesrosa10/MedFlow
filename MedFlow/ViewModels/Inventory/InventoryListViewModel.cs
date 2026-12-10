using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Inventory
{
    public class InventoryListViewModel
    {
        public int InventoryID { get; set; }
        public string BloodTypeName { get; set; } = null!;
        public int AvailableQuantity { get; set; }
        public string QuantityUnit { get; set; } = null!;
        public AvailabilityStatus AvailabilityStatus { get; set; }
        public DateTime LastUpdatedAt { get; set; }
    }
}