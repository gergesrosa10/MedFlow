using System.ComponentModel.DataAnnotations;

namespace MedFlow.Models
{
    public class HospitalPublicSettings
    {
        [Key]
        public int SettingID { get; set; }

        // FK -> Organization
        public int OrganizationID { get; set; }
        public Organization Organization { get; set; } = null!;

        public bool ShowOrganizationName { get; set; }
        public bool ShowLocation { get; set; }
        public bool ShowBloodTypes { get; set; }
        public bool ShowExactQuantities { get; set; }
        public bool ShowAvailabilityStatus { get; set; }
        public bool ShowAppointmentAvailability { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
