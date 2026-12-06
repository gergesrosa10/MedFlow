using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class Report
    {
        public int ReportID { get; set; }
        public ApplicationUser ReporterUserID { get; set; }
        public ApplicationUser? ReportedUserID { get; set; }
        public IndividualBloodRequest? RequestID { get; set; }
        public string ReportType { get; set; }
        public string Description { get; set; }
        public ReportStatus ReportStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }

    }
}
