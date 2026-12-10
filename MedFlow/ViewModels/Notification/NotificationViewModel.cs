namespace MedFlow.ViewModels.Notification
{
    public class NotificationViewModel
    {
        public int NotificationID { get; set; }
        public string Title { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string NotificationType { get; set; } = null!;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
