using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Account;

public class ProfileViewModel
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
}
