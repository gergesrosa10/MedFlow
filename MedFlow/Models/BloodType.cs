namespace MedFlow.Models
{
    public class BloodType
    {
        public int BloodTypeID { get; set; }
        public string BloodTypeName { get; set; } = null!;
        public ICollection<DonorProfile> DonorProfiles { get; set; }
    = new List<DonorProfile>();

        public ICollection<IndividualBloodRequest> IndividualRequests { get; set; }
            = new List<IndividualBloodRequest>();
    }
}
