using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Request
{
    public class RequestEditViewModel
    {
        public int RequestID { get; set; }

        // Shown as read-only text: the blood type can't change after donors responded
        [ValidateNever]
        [Display(Name = "Blood Type")]
        public string BloodTypeName { get; set; } = "";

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

        [ValidateNever] public IEnumerable<SelectListItem> Facilities { get; set; } = new List<SelectListItem>();
    }
}
