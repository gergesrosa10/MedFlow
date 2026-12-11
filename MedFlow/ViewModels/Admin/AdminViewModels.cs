using System.ComponentModel.DataAnnotations;
using MedFlow.Models;
using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Admin;

public class ApprovalsViewModel
{
    public int PendingApprovals { get; set; }
    public int OpenReports { get; set; }
    public int Facilities { get; set; }
    public List<Organization> Pending { get; set; } = new();
    public List<Organization> Approved { get; set; } = new();
    public List<Models.Report> Reports { get; set; } = new();
    public List<AdminActionLog> Recent { get; set; } = new();
}

public class FacilityFormViewModel
{
    public int FacilityID { get; set; }
    [Required, StringLength(200), Display(Name = "Facility name")] public string FacilityName { get; set; } = "";
    public FacilityType FacilityType { get; set; }
    [Required, StringLength(500)] public string Address { get; set; } = "";
    [Required, StringLength(200), Display(Name = "City")] public string Location { get; set; } = "";
}
