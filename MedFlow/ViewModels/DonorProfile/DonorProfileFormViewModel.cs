using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.DonorProfile;

public class DonorProfileFormViewModel
{
    [Required(ErrorMessage = "Choose a blood type")] public int? BloodTypeID { get; set; }
    public List<SelectListItem> BloodTypes { get; set; } = new();
}
