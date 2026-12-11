using MedFlow.Models.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.Appointment;

public class BookSlotRow
{
    public int SlotID { get; set; }
    public string Organization { get; set; } = "";
    public string? City { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public int SpotsLeft { get; set; }
}

public class BookViewModel
{
    public string Type { get; set; } = "General";           // "RequestBased" or "General"
    public int? RequestID { get; set; }
    public int? OrganizationID { get; set; }
    public List<SelectListItem> Requests { get; set; } = new();
    public List<BookSlotRow> Slots { get; set; } = new();
}

public class MyAppointmentRow
{
    public int AppointmentID { get; set; }
    public string Organization { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public AppointmentType Type { get; set; }
    public AppointmentStatus Status { get; set; }
    public int? RequestID { get; set; }
    public string? RequestBloodType { get; set; }
    public DateOnly? NeededByDate { get; set; }   // different from the appointment date (FR-105)
    public bool CanCancel { get; set; }
}
