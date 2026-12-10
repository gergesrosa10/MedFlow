using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Request
{
    public class RequestCreateViewModel
    {
        [Range(1, int.MaxValue, ErrorMessage = "Please select a blood type.")]
        [Display(Name = "Blood Type")]
        public int BloodTypeID { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Please select a medical facility.")]
        [Display(Name = "Medical Facility")]
        public int FacilityID { get; set; }

        [Range(1, 100, ErrorMessage = "Quantity must be between 1 and 100.")]
        [Display(Name = "Required Quantity")]
        public int RequiredQuantity { get; set; }

        [Required(ErrorMessage = "Please enter the unit (e.g. bags).")]
        [StringLength(20)]
        [Display(Name = "Unit")]
        public string QuantityUnit { get; set; } = null!;

        [DataType(DataType.Date)]
        [Display(Name = "Needed By")]
        public DateOnly? NeededByDate { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        // Dropdown data - filled by the controller, not posted by the form
        [ValidateNever] public IEnumerable<SelectListItem> BloodTypes { get; set; } = new List<SelectListItem>();
        [ValidateNever] public IEnumerable<SelectListItem> Facilities { get; set; } = new List<SelectListItem>();
    }
}
