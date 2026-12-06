namespace MedFlow.Models
{
    public class Notification
    {
        public int NotificationID { get; set; }

        // FK -> ApplicationUser (nullable in ERD)
        public int? UserID { get; set; }
        public ApplicationUser? User { get; set; }

        // FK -> Organization (nullable in ERD)
        public int? OrganizationID { get; set; }
        public Organization? Organization { get; set; }

        public string Title { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string NotificationType { get; set; } = null!;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
