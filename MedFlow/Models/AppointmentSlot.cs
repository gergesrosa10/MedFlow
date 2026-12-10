using MedFlow.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class AppointmentSlot
    {
        [Key]
        public int SlotID { get; set; }

        // FK -> Organization
        public int OrganizationID { get; set; }
        public Organization Organization { get; set; } = null!;

        public DateOnly AppointmentDate { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int Capacity { get; set; }
        public int AvailableCapacity { get; set; }
        public SlotStatus SlotStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        // One slot -> many appointments
        public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    }
}
