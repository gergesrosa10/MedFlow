using MedFlow.Data;
using MedFlow.Services;
using MedFlow.ViewModels.Notification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.Controllers
{
    [Authorize]
    public class NotificationController(ApplicationDbContext context, CurrentOrganization orgs) : Controller
    {
        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Notifications addressed to me, or (for organization users) to my organization.
        private async Task<IQueryable<Models.Notification>> MineAsync()
        {
            var userId = CurrentUserId;
            var org = User.IsInRole("Organization") ? await orgs.GetAsync(User) : null;
            var orgId = org?.OrganizationID;
            return context.Notifications.Where(n => n.UserID == userId || (orgId != null && n.OrganizationID == orgId));
        }

        public async Task<IActionResult> Index()
        {
            var list = await (await MineAsync()).AsNoTracking()
                .OrderByDescending(n => n.CreatedAt).Take(100)
                .Select(n => new NotificationViewModel
                {
                    NotificationID = n.NotificationID, Title = n.Title, Message = n.Message,
                    NotificationType = n.NotificationType, IsRead = n.IsRead, CreatedAt = n.CreatedAt
                })
                .ToListAsync();
            return View(list);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var n = await (await MineAsync()).FirstOrDefaultAsync(x => x.NotificationID == id);
            if (n == null) return NotFound();
            if (!n.IsRead) { n.IsRead = true; await context.SaveChangesAsync(); }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            await (await MineAsync()).Where(n => !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
            return RedirectToAction(nameof(Index));
        }
    }
}
