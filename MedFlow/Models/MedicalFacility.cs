using System.ComponentModel.DataAnnotations;
using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class MedicalFacility
    {
        public int FacilityID { get; set; }

        [Required, MaxLength(200)]
        public string FacilityName { get; set; } = null!;

        public FacilityType FacilityType { get; set; }

        [Required, MaxLength(500)]
        public string Address { get; set; } = null!;

        // City or supported location information
        [Required, MaxLength(200)]
        public string Location { get; set; } = null!;

        public bool IsRegisteredOnPlatform { get; set; }

        // Nullable FK -> Organization (NULL = external facility, not on MedFlow)
        public int? OrganizationID { get; set; }
        public Organization? Organization { get; set; }

        public FacilityStatus FacilityStatus { get; set; } = FacilityStatus.Active;
    }
}