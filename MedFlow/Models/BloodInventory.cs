using MedFlow.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class BloodInventory
    {
        [Key]
        public int InventoryID { get; set; }
        public int OrganizationID { get; set; }
        public Organization Organization { get; set; }
        public int BloodTypeID { get; set; }
        public BloodType BloodType { get; set; }
        public int AvailableQuantity { get; set; }
        public string QuantityUnit { get; set; }
        public AvailabilityStatus AvailabilityStatus { get; set; }
        public DateTime LastUpdatedAt { get; set; }
    }
}
