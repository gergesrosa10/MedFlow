using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Appointment
{
    // Organization side: one row of the list and the details page
    public class ManageAppointmentViewModel
    {
        public int AppointmentID { get; set; }
        public string DonorName { get; set; } = null!;
        public string DonorBloodType { get; set; } = null!;
        public AppointmentType AppointmentType { get; set; }
        public int? RequestID { get; set; }
        public AppointmentStatus AppointmentStatus { get; set; }
        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        // Filled by the controller from the status and the time
        public bool CanConfirm { get; set; }
        public bool CanCancel { get; set; }
        public bool CanComplete { get; set; }
        public bool CanNoShow { get; set; }
    }
}
