using MedFlow.Models.Enums;
using Microsoft.AspNetCore.Identity;

namespace MedFlow.Models
{
    public class ApplicationUser : IdentityUser<int>
    {
        public string FullName { get; set; } = null!;

        public string? ProfileImage { get; set; }
        public AccountStatus AccountStatus { get; set; } = AccountStatus.Active;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }


    }
}
