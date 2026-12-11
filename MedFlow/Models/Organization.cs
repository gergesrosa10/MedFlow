using System.ComponentModel.DataAnnotations;
using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class Organization
    {
        public int OrganizationID { get; set; }

        [Required, MaxLength(200)]
        public string OrganizationName { get; set; } = null!;

        public OrganizationType OrganizationType { get; set; }

        [Required, EmailAddress, MaxLength(256)]
        public string Email { get; set; } = null!;

        [Required, MaxLength(500)]
        public string Address { get; set; } = null!;

        [MaxLength(100)]
        public string? LicenseNumber { get; set; }

        // FK -> MedicalFacility
        public int FacilityID { get; set; }
        public MedicalFacility Facility { get; set; } = null!;

        // A new organization waits for admin approval
        public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Pending;
        public OrganizationStatus OrganizationStatus { get; set; } = OrganizationStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation: one Organization has many authorized users
        public ICollection<OrganizationUser> OrganizationUsers { get; set; } = new List<OrganizationUser>();
    }
}