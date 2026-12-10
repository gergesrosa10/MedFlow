using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.DonorResponse
{
    public class AvailableRequestViewModel
    {
        public int RequestID { get; set; }
        public string BloodTypeName { get; set; } = null!;
        public string FacilityName { get; set; } = null!;   
        public string FacilityAddress { get; set; } = null!;
        public int RequiredQuantity { get; set; }
        public string QuantityUnit { get; set; } = null!;
        public DateOnly? NeededByDate { get; set; }
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        // Filled when this donor already responded (lets the view show Interested / Withdraw)
        public int? ResponseID { get; set; }
        public DonorResponseStatus? MyResponseStatus { get; set; }
    }
}
