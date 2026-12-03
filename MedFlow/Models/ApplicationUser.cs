using Microsoft.AspNetCore.Identity;

namespace MedFlow.Models
{
    public class ApplicationUser : IdentityUser<int>
    {
        public string FullName { get; set; } = null!;
        public string? ProfileImage { get; set; }
    }
}
