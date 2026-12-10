using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class OrganizationResponse
    {
        public int OrganizationResponseID { get; set; }
        public int OrganizationRequestID { get; set; }
        public OrganizationBloodRequest OrganizationRequest { get; set; }
        public int RespondingOrganizationID { get; set; }
        public Organization RespondingOrganization { get; set; }
        public int OfferedQuantity { get; set; }
        public string QuantityUnit { get; set; }
        public OrganizationResponseStatus ResponseStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
