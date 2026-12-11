using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Account;

public class ResetPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 8)] public string Password { get; set; } = "";
    [DataType(DataType.Password), Compare(nameof(Password))] public string ConfirmPassword { get; set; } = "";
    [Required] public string Token { get; set; } = "";
}
