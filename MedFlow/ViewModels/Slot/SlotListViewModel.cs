using MedFlow.Models.Enums;

namespace MedFlow.ViewModels.Slot
{
    public class SlotListViewModel
    {
        public int SlotID { get; set; }
        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int Capacity { get; set; }
        public int AvailableCapacity { get; set; }

        // Bookings that use capacity (Pending, Confirmed, Completed, NoShow)
        public int BookedCount { get; set; }

        // Pending or Confirmed bookings - they block deactivation
        public int ActiveBookings { get; set; }

        public SlotStatus SlotStatus { get; set; }

        public bool CanEdit { get; set; }
        public bool CanDeactivate { get; set; }
    }
}
