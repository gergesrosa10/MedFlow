using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class DonorProfile
    {
        public int DonorProfileID { get; set; }
        public ApplicationUser UserID { get; set; }

        public BloodType BloodtypeID { get; set; }
        public DonorStatus DonorStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

    }
}
