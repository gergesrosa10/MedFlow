using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Visibility
{
    // One field for each flag of HospitalPublicSettings.
    public class VisibilitySettingsViewModel
    {
        // Read-only information for the page header (not posted)
        public string OrganizationName { get; set; } = "";
        public bool HasSavedSettings { get; set; }
        public DateTime? UpdatedAt { get; set; }

        [Display(Name = "Show organization name")]
        public bool ShowOrganizationName { get; set; }

        [Display(Name = "Show location")]
        public bool ShowLocation { get; set; }

        [Display(Name = "Show blood types")]
        public bool ShowBloodTypes { get; set; }

        [Display(Name = "Show exact quantities")]
        public bool ShowExactQuantities { get; set; }

        [Display(Name = "Show general availability status")]
        public bool ShowAvailabilityStatus { get; set; }

        [Display(Name = "Show appointment availability")]
        public bool ShowAppointmentAvailability { get; set; }
    }
}
