using MedFlow.Data;
using MedFlow.Models;

namespace MedFlow.Services;

/// <summary>Adds in-platform notifications (FR-106..FR-110). Caller saves changes.</summary>
public class NotificationService(ApplicationDbContext db)
{
    public void ToUser(int userId, string title, string message, string type) =>
        db.Notifications.Add(new Notification
        {
            UserID = userId, Title = title, Message = message, NotificationType = type, CreatedAt = DateTime.UtcNow
        });

    public void ToOrganization(int organizationId, string title, string message, string type) =>
        db.Notifications.Add(new Notification
        {
            OrganizationID = organizationId, Title = title, Message = message, NotificationType = type,
            CreatedAt = DateTime.UtcNow
        });

    public void Log(int adminId, string action, string? target = null) =>
        db.AdminActionLogs.Add(new AdminActionLog { AdminUserID = adminId, Action = action, Target = target });
}
