using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedFlow.ViewModels.Appointment
{
    // Donor page: slots that can be booked
    public class AvailableSlotsViewModel
    {
        // Selected blood request (null = General Voluntary Donation)
        public int? RequestID { get; set; }

        // Requests the donor showed interest in and can still book for
        public List<SelectListItem> InterestedRequests { get; set; } = new();

        public string? ErrorMessage { get; set; }

        public List<AvailableSlotItem> Slots { get; set; } = new();
    }

    public class AvailableSlotItem
    {
        public int SlotID { get; set; }
        public string OrganizationName { get; set; } = null!;
        public string? Location { get; set; }
        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int AvailableCapacity { get; set; }

        // The donor already holds a booking on this slot
        public bool AlreadyBooked { get; set; }
    }
}
