using System.ComponentModel.DataAnnotations;

namespace MedFlow.ViewModels.Slot
{
    // Used by Create and Edit
    public class SlotFormViewModel
    {
        public int SlotID { get; set; }

        [Required(ErrorMessage = "Please choose the date.")]
        [DataType(DataType.Date)]
        [Display(Name = "Date")]
        public DateOnly? AppointmentDate { get; set; }

        [Required(ErrorMessage = "Please choose the start time.")]
        [DataType(DataType.Time)]
        [Display(Name = "Start time")]
        public TimeOnly? StartTime { get; set; }

        [Required(ErrorMessage = "Please choose the end time.")]
        [DataType(DataType.Time)]
        [Display(Name = "End time")]
        public TimeOnly? EndTime { get; set; }

        [Required(ErrorMessage = "Please enter the capacity.")]
        [Range(1, 1000, ErrorMessage = "Capacity must be between 1 and 1000.")]
        [Display(Name = "Capacity")]
        public int? Capacity { get; set; }

        // Edit page only - filled by the controller, not posted by the form
        // Bookings that still use capacity (everything except Cancelled)
        public int BookedCount { get; set; }

        // True when the slot already has bookings: only the capacity can change then
        public bool ScheduleLocked { get; set; }
    }
}
