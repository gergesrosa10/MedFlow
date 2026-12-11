using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Account;

public class RegisterViewModel
{
    // Individual, Hospital or BloodBank (BR-04: organizations use organization accounts)
    public string AccountType { get; set; } = "Individual";

    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8)] public string Password { get; set; } = "";
    [DataType(DataType.Password), Compare(nameof(Password)), Display(Name = "Confirm password")] public string ConfirmPassword { get; set; } = "";

    // Organization-only details (validated in the controller)
    [StringLength(200), Display(Name = "Organization name")] public string? OrganizationName { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(200), Display(Name = "City")] public string? City { get; set; }
    [StringLength(100), Display(Name = "License number")] public string? LicenseNumber { get; set; }
}
