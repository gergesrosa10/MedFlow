using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;

namespace MedFlow.Controllers;

[Authorize(Roles = "Admin")]
public class AdminUsersController(ApplicationDbContext db, UserManager<ApplicationUser> users,
    ILogger<AdminUsersController> log) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await users.Users.OrderBy(u => u.FullName).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, AccountStatus status)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user == null) return NotFound();
        if (await users.IsInRoleAsync(user, "Admin")) return BadRequest();
        user.AccountStatus = status;
        user.UpdatedAt = DateTime.UtcNow;
        await users.UpdateSecurityStampAsync(user); // saves and ends old sessions
        log.LogInformation("Admin {Admin} set user {User} to {Status}", users.GetUserId(User), id, status);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Reports() =>
        View(await db.Set<Report>().Include(r => r.ReporterUser).Include(r => r.ReportedUser)
            .OrderByDescending(r => r.CreatedAt).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewReport(int id, ReportStatus status)
    {
        var report = await db.Set<Report>().FindAsync(id);
        if (report == null) return NotFound();
        report.ReportStatus = status;
        report.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        log.LogInformation("Admin {Admin} set report {Report} to {Status}", users.GetUserId(User), id, status);
        return RedirectToAction(nameof(Reports));
    }
}
