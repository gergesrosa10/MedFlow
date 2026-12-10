using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Account;

public class ForgotPasswordViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}
