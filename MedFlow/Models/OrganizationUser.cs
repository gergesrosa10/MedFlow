using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class OrganizationUser
    {
        public int OrganizationUserID { get; set; }

        // FK -> Organization
        public int OrganizationID { get; set; }
        public Organization Organization { get; set; } = null!;

        // FK -> ApplicationUser
        public int UserID { get; set; }
        public ApplicationUser User { get; set; } = null!;

        // Role inside the organization, e.g. "Admin", "Staff"
        [Required, MaxLength(50)]
        public string OrganizationRole { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}