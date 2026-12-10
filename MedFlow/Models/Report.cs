using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class Report
    {
        public int ReportID { get; set; }
        public int ReporterUserID { get; set; }
        public ApplicationUser ReporterUser { get; set; }
        public int? ReportedUserID { get; set; }
        public ApplicationUser? ReportedUser { get; set; }
        public int? RequestID { get; set; }
        public IndividualBloodRequest? Request { get; set; }
        public string ReportType { get; set; }
        public string Description { get; set; }
        public ReportStatus ReportStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }

    }
}
