using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Report;

public class ReportCreateViewModel
{
    public int? ReportedUserID { get; set; }
    public int? RequestID { get; set; }
    [Required, StringLength(50)] public string ReportType { get; set; } = "";
    [Required, StringLength(1000)] public string Description { get; set; } = "";
}
