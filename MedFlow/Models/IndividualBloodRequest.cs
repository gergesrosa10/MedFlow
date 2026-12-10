using MedFlow.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class IndividualBloodRequest
    {
        [Key]
        public int RequestID { get; set; }

        // FK -> ApplicationUser
        public int UserID { get; set; }
        public ApplicationUser User { get; set; } = null!;

        // FK -> BloodType
        public int BloodTypeID { get; set; }
        public BloodType BloodType { get; set; } = null!;

        // FK -> MedicalFacility
        public int FacilityID { get; set; }
        public MedicalFacility Facility { get; set; } = null!;

        public int RequiredQuantity { get; set; }
        public string QuantityUnit { get; set; } = null!;
        public DateOnly? NeededByDate { get; set; }
        public string? Description { get; set; }
        public IndividualRequestStatus RequestStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        // One request -> many donor responses
        public ICollection<DonorResponse> DonorResponses { get; set; } = new List<DonorResponse>();
    }
}
