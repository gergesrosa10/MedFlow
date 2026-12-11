using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Appointment
{
    // Donor side: one of my own appointments
    public class MyAppointmentViewModel
    {
        public int AppointmentID { get; set; }
        public string OrganizationName { get; set; } = null!;
        public string OrganizationAddress { get; set; } = null!;
        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public AppointmentType AppointmentType { get; set; }
        public int? RequestID { get; set; }
        public AppointmentStatus AppointmentStatus { get; set; }
        public DateTime CreatedAt { get; set; }

        public bool CanCancel { get; set; }
    }
}
