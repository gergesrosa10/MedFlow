using MedFlow.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class OrganizationBloodRequest
    {
        [Key]
        public int OrganizationRequestID { get; set; }
        public int OrganizationID { get; set; }
        public Organization Organization { get; set; } = null!;
        public int BloodTypeID { get; set; }
        public BloodType BloodType { get; set; } = null!;
        public int RequiredQuantity { get; set; }
        public string QuantityUnit { get; set; }
        public string? Description { get; set; }
        public OrganizationRequestStatus RequestStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
  
    }
}
