using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Request
{
    public class RequestListViewModel
    {
        public int RequestID { get; set; }
        public string BloodTypeName { get; set; } = null!;
        public string FacilityName { get; set; } = null!;
        public int RequiredQuantity { get; set; }
        public string QuantityUnit { get; set; } = null!;
        public DateOnly? NeededByDate { get; set; }
        public IndividualRequestStatus RequestStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public int InterestedCount { get; set; }
    }
}
