namespace MedFlow.ViewModels.Appointment
{
    // Booking confirmation page. Only SlotID and RequestID are posted;
    // everything else is filled again by the controller.
    public class BookAppointmentViewModel
    {
        public int SlotID { get; set; }

        // NULL = General Voluntary Donation, value = Request-Based Donation
        public int? RequestID { get; set; }

        public string OrganizationName { get; set; } = "";
        public string? Location { get; set; }
        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int AvailableCapacity { get; set; }

        // Short text about the blood request (request-based bookings only)
        public string? RequestSummary { get; set; }

        public bool IsRequestBased => RequestID.HasValue;
    }
}
