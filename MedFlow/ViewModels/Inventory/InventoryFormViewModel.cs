using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.Inventory
{
    public class InventoryFormViewModel
    {
        public int InventoryID { get; set; }

        [Required(ErrorMessage = "Please choose a blood type.")]
        [Display(Name = "Blood type")]
        public int? BloodTypeID { get; set; }

        // Only shown (read-only) on the Edit page
        public string? BloodTypeName { get; set; }

        [Required(ErrorMessage = "Please enter the quantity.")]
        [Range(0, 100000, ErrorMessage = "Quantity cannot be negative.")]
        [Display(Name = "Available quantity")]
        public int? AvailableQuantity { get; set; }

        [Required, StringLength(20)]
        [Display(Name = "Unit")]
        public string QuantityUnit { get; set; } = "Units";

        // Dropdown items for the Create page
        public List<SelectListItem> BloodTypes { get; set; } = new();
    }
}