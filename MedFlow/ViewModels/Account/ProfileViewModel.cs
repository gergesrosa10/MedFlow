using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Account;

public class ProfileViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    public string? Email { get; set; }
}
