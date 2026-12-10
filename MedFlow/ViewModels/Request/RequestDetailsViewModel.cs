using MedFlow.Models.Enums;
using MedFlow.ViewModels.DonorResponse;

namespace MedFlow.ViewModels.Request
{
    public class RequestDetailsViewModel
    {
        public int RequestID { get; set; }
        public string BloodTypeName { get; set; } = null!;
        public string FacilityName { get; set; } = null!;
        public string FacilityAddress { get; set; } = null!;
        public int RequiredQuantity { get; set; }
        public string QuantityUnit { get; set; } = null!;
        public DateOnly? NeededByDate { get; set; }
        public string? Description { get; set; }
        public IndividualRequestStatus RequestStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        public bool CanEdit { get; set; }
        public bool CanCancel { get; set; }

        public List<DonorResponseViewModel> Responses { get; set; } = new();
    }
}
