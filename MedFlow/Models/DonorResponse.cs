using MedFlow.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class DonorResponse
    {
        [Key]
        public int ResponseID { get; set; }

        // FK -> IndividualBloodRequest
        public int RequestID { get; set; }
        public IndividualBloodRequest Request { get; set; } = null!;

        // FK -> DonorProfile
        public int DonorProfileID { get; set; }
        public DonorProfile DonorProfile { get; set; } = null!;

        public DonorResponseStatus ResponseStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
