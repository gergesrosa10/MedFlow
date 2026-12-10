using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.DonorProfile;

namespace MedFlow.Controllers;

[Authorize(Roles = "Individual")]
public class DonorProfileController(ApplicationDbContext db, UserManager<ApplicationUser> users) : Controller
{
    private Task<DonorProfile?> Mine()
    {
        var id = int.Parse(users.GetUserId(User)!);
        return db.Set<DonorProfile>().FirstOrDefaultAsync(d => d.UserID == id);
    }

    private async Task<IActionResult> Form(DonorProfileFormViewModel m, DonorProfile? p)
    {
        m.BloodTypes = await db.Set<BloodType>()
            .Select(b => new SelectListItem(b.BloodTypeName, b.BloodTypeID.ToString())).ToListAsync();
        ViewData["Status"] = p?.DonorStatus;
        return View("Index", m);
    }

    public async Task<IActionResult> Index()
    {
        var p = await Mine();
        return await Form(new DonorProfileFormViewModel { BloodTypeID = p?.BloodTypeID }, p);
    }

    // Creates the profile the first time, updates it afterwards.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DonorProfileFormViewModel m)
    {
        var p = await Mine();
        if (!ModelState.IsValid || await db.Set<BloodType>().FindAsync(m.BloodTypeID) == null)
            return await Form(m, p);
        if (p == null)
        {
            p = new DonorProfile { UserID = int.Parse(users.GetUserId(User)!) };
            db.Add(p);
        }
        p.BloodTypeID = m.BloodTypeID!.Value;
        p.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Message"] = "Donor profile saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus()
    {
        var p = await Mine();
        if (p == null) return NotFound();
        p.DonorStatus = p.DonorStatus == DonorStatus.Active ? DonorStatus.Inactive : DonorStatus.Active;
        p.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
