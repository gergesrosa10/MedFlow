using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class DonorProfile
    {
        public int DonorProfileID { get; set; }
        public int UserID { get; set; }
        public ApplicationUser User { get; set; }

        public int BloodtypeID { get; set; }
        public BloodType Bloodtype { get; set; }
        public DonorStatus DonorStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

    }
}
