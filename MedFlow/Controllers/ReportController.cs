using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Report;

namespace MedFlow.Controllers;

[Authorize]
public class ReportController(ApplicationDbContext db, UserManager<ApplicationUser> users) : Controller
{
    [HttpGet] public IActionResult Create(int? reportedUserId, int? requestId) =>
        View(new ReportCreateViewModel { ReportedUserID = reportedUserId, RequestID = requestId });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReportCreateViewModel m)
    {
        var me = int.Parse(users.GetUserId(User)!);
        if (m.ReportedUserID == null && m.RequestID == null)
            ModelState.AddModelError("", "Choose a request or an account to report.");
        if (m.ReportedUserID == me)
            ModelState.AddModelError("", "You cannot report yourself.");
        if (m.ReportedUserID != null && await users.FindByIdAsync(m.ReportedUserID.ToString()!) == null)
            ModelState.AddModelError("", "Account not found.");
        if (m.RequestID != null && await db.Set<IndividualBloodRequest>().FindAsync(m.RequestID) == null)
            ModelState.AddModelError("", "Request not found.");
        if (!ModelState.IsValid) return View(m);

        // When a request is reported, the request owner becomes the reported account so admins can act on it.
        var reportedUser = m.ReportedUserID;
        if (m.RequestID != null && reportedUser == null)
            reportedUser = await db.Set<IndividualBloodRequest>().Where(r => r.RequestID == m.RequestID).Select(r => (int?)r.UserID).FirstOrDefaultAsync();
        db.Add(new Report { ReporterUserID = me, ReportedUserID = reportedUser, RequestID = m.RequestID,
            ReportType = m.ReportType, Description = m.Description, ReportStatus = ReportStatus.Pending, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        TempData["Success"] = "Report sent. An administrator will review it.";
        return RedirectToAction("Index", "Home");
    }
}
