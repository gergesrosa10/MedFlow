using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;

namespace MedFlow.Controllers;

[Authorize(Roles = "Admin")]
public class AdminUsersController(ApplicationDbContext db, UserManager<ApplicationUser> users, NotificationService notes) : Controller
{
    public async Task<IActionResult> Index()
    {
        var all = await users.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync();
        var admins = (await users.GetUsersInRoleAsync("Admin")).Select(u => u.Id).ToHashSet();
        ViewData["Admins"] = admins;
        return View(all);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, AccountStatus status)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user == null) return NotFound();
        if (await users.IsInRoleAsync(user, "Admin")) return BadRequest();
        user.AccountStatus = status;
        user.UpdatedAt = DateTime.UtcNow;
        await users.UpdateSecurityStampAsync(user); // saves and ends old sessions
        notes.Log(int.Parse(users.GetUserId(User)!), $"Set account {status}", $"#{id} {user.Email}");
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Reports() =>
        View(await db.Reports.AsNoTracking().Include(r => r.ReporterUser).Include(r => r.ReportedUser)
            .OrderBy(r => r.ReportStatus).ThenByDescending(r => r.CreatedAt).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewReport(int id, ReportStatus status, string? returnTo)
    {
        var report = await db.Reports.FindAsync(id);
        if (report == null) return NotFound();
        report.ReportStatus = status;
        report.ReviewedAt = DateTime.UtcNow;
        notes.Log(int.Parse(users.GetUserId(User)!), $"Report marked {status}", $"report #{id}");
        await db.SaveChangesAsync();
        return returnTo == "approvals" ? RedirectToAction("Approvals", "Admin") : RedirectToAction(nameof(Reports));
    }

    // FR-115: take action on a reported request (cancel it so donors no longer see it)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelReportedRequest(int reportId)
    {
        var report = await db.Reports.Include(r => r.Request).FirstOrDefaultAsync(r => r.ReportID == reportId);
        if (report?.Request == null) return NotFound();
        if (report.Request.RequestStatus is IndividualRequestStatus.Active or IndividualRequestStatus.Pending or IndividualRequestStatus.PartiallyFulfilled)
        {
            report.Request.RequestStatus = IndividualRequestStatus.Cancelled;
            report.Request.UpdatedAt = DateTime.UtcNow;
            notes.ToUser(report.Request.UserID, "Your request was removed", $"Request #{report.Request.RequestID} was cancelled by an administrator after a report.", "RequestCancelled");
        }
        report.ReportStatus = ReportStatus.Resolved;
        report.ReviewedAt = DateTime.UtcNow;
        notes.Log(int.Parse(users.GetUserId(User)!), "Cancelled reported request", $"request #{report.RequestID}");
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Reports));
    }
}
