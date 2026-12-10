using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.DonorResponse
{
    public class DonorResponseViewModel
    {
        public int ResponseID { get; set; }
        public string DonorName { get; set; } = null!;
        public DonorResponseStatus ResponseStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
