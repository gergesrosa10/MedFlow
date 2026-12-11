namespace MedFlow.Models
{
    // Administrative actions are recorded for accountability (FR-119, NFR-11).
    public class AdminActionLog
    {
        public int AdminActionLogID { get; set; }
        public int AdminUserID { get; set; }
        public string Action { get; set; } = null!;
        public string? Target { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
