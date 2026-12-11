using System.ComponentModel.DataAnnotations;
using MedFlow.Models.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.Org;

public class OrgProfileViewModel
{
    [Required, StringLength(200), Display(Name = "Organization name")] public string OrganizationName { get; set; } = "";
    [Required, StringLength(500)] public string Address { get; set; } = "";
    public string? Type { get; set; }
    public string? Email { get; set; }
    public string? LicenseNumber { get; set; }
}

public class PublicSettingsViewModel
{
    [Display(Name = "Show organization name")] public bool ShowOrganizationName { get; set; }
    [Display(Name = "Show location")] public bool ShowLocation { get; set; }
    [Display(Name = "Show blood types")] public bool ShowBloodTypes { get; set; }
    [Display(Name = "Show exact quantities")] public bool ShowExactQuantities { get; set; }
    [Display(Name = "Show availability status")] public bool ShowAvailabilityStatus { get; set; }
    [Display(Name = "Show appointment availability")] public bool ShowAppointmentAvailability { get; set; }
}

public class DashboardViewModel
{
    public string OrganizationName { get; set; } = "";
    public int Available { get; set; }
    public int Limited { get; set; }
    public int Unavailable { get; set; }
    public int Threshold { get; set; }
    public List<(string BloodType, string Status, int Quantity, string Unit)> LowStock { get; set; } = new();
    public List<IncomingRequestViewModel> Incoming { get; set; } = new();
}

public class IncomingRequestViewModel
{
    public int OrganizationRequestID { get; set; }
    public string BloodType { get; set; } = "";
    public int RequiredQuantity { get; set; }
    public string Unit { get; set; } = "";
    public string FromOrganization { get; set; } = "";
    public OrganizationRequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public int AcceptedQuantity { get; set; }
    public string? Description { get; set; }
    public OrganizationResponseStatus? MyResponse { get; set; }
    public int? MyResponseId { get; set; }
    public int? MyOffer { get; set; }
}

public class OrgRequestCreateViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a blood type.")] public int BloodTypeID { get; set; }
    [Range(1, 10000, ErrorMessage = "Quantity must be at least 1.")] public int RequiredQuantity { get; set; }
    [Required, StringLength(20)] public string QuantityUnit { get; set; } = "units";
    [Range(1, 30, ErrorMessage = "Choose between 1 and 30 days.")] [Display(Name = "Valid for (days)")] public int ValidDays { get; set; } = 7;
    [StringLength(500)] public string? Description { get; set; }
    public List<SelectListItem> BloodTypes { get; set; } = new();
}

public class OrgRequestResponseRow
{
    public int ResponseID { get; set; }
    public string Organization { get; set; } = "";
    public int OfferedQuantity { get; set; }
    public string Unit { get; set; } = "";
    public OrganizationResponseStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class OrgRequestDetailsViewModel
{
    public int OrganizationRequestID { get; set; }
    public string BloodType { get; set; } = "";
    public int RequiredQuantity { get; set; }
    public int AcceptedQuantity { get; set; }
    public string Unit { get; set; } = "";
    public string FromOrganization { get; set; } = "";
    public string? Description { get; set; }
    public OrganizationRequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsOwner { get; set; }
    public List<OrgRequestResponseRow> Responses { get; set; } = new();
    public OrgRequestResponseRow? MyResponse { get; set; }
}

public class OrgRequestIndexViewModel
{
    public List<IncomingRequestViewModel> Mine { get; set; } = new();
    public List<IncomingRequestViewModel> Incoming { get; set; } = new();
    public Dictionary<int, int> ResponseCounts { get; set; } = new();
}

public class SlotFormViewModel
{
    public int SlotID { get; set; }
    [Required, DataType(DataType.Date), Display(Name = "Date")] public DateOnly? AppointmentDate { get; set; }
    [Required, DataType(DataType.Time), Display(Name = "Start time")] public TimeOnly? StartTime { get; set; }
    [Required, DataType(DataType.Time), Display(Name = "End time")] public TimeOnly? EndTime { get; set; }
    [Range(1, 500, ErrorMessage = "Capacity must be between 1 and 500.")] public int Capacity { get; set; } = 5;
}

public class SlotRow
{
    public int SlotID { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public int Capacity { get; set; }
    public int Available { get; set; }
    public SlotStatus Status { get; set; }
}

public class BookingRow
{
    public int AppointmentID { get; set; }
    public string Donor { get; set; } = "";
    public string BloodType { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public AppointmentType Type { get; set; }
    public int? RequestID { get; set; }
    public AppointmentStatus Status { get; set; }
}

public class SlotsIndexViewModel
{
    public List<SlotRow> Slots { get; set; } = new();
    public List<BookingRow> Bookings { get; set; } = new();
}
