using MedFlow.Models.Enums;

namespace MedFlow.Models
{
    public class Appointment
    {
        public int AppointmentID { get; set; }

        // FK -> AppointmentSlot
        public int SlotID { get; set; }
        public AppointmentSlot Slot { get; set; } = null!;

        // FK -> ApplicationUser
        public int UserID { get; set; }
        public ApplicationUser User { get; set; } = null!;

        // FK -> DonorProfile
        public int DonorProfileID { get; set; }
        public DonorProfile DonorProfile { get; set; } = null!;

        // Nullable FK -> IndividualBloodRequest
        public int? RequestID { get; set; }
        public IndividualBloodRequest? Request { get; set; }

        public AppointmentType AppointmentType { get; set; }
        public AppointmentStatus AppointmentStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
