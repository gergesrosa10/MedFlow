using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Org;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers;

// Appointment slots and bookings managed by the participating organization (FR-88..FR-90, FR-100..FR-102).
[Authorize(Roles = "Organization")]
public class SlotsController(ApplicationDbContext db, CurrentOrganization orgs, NotificationService notes) : Controller
{
    private static bool Active(AppointmentStatus s) => s is AppointmentStatus.Pending or AppointmentStatus.Confirmed;

    public async Task<IActionResult> Index()
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var slots = await db.AppointmentSlots.AsNoTracking().Where(s => s.OrganizationID == org.OrganizationID && s.AppointmentDate >= today)
            .OrderBy(s => s.AppointmentDate).ThenBy(s => s.StartTime)
            .Select(s => new SlotRow { SlotID = s.SlotID, Date = s.AppointmentDate, Start = s.StartTime, End = s.EndTime,
                Capacity = s.Capacity, Available = s.AvailableCapacity, Status = s.SlotStatus }).ToListAsync();
        var bookings = await db.Appointments.AsNoTracking()
            .Where(a => a.Slot.OrganizationID == org.OrganizationID && a.Slot.AppointmentDate >= today.AddDays(-7))
            .OrderBy(a => a.Slot.AppointmentDate).ThenBy(a => a.Slot.StartTime)
            .Select(a => new BookingRow { AppointmentID = a.AppointmentID, Donor = a.User.FullName, BloodType = a.DonorProfile.Bloodtype.BloodTypeName,
                Date = a.Slot.AppointmentDate, Start = a.Slot.StartTime, Type = a.AppointmentType, RequestID = a.RequestID, Status = a.AppointmentStatus })
            .ToListAsync();
        return View(new SlotsIndexViewModel { Slots = slots, Bookings = bookings });
    }

    [HttpGet] public async Task<IActionResult> Create() =>
        await orgs.GetApprovedAsync(User) == null ? RedirectToAction("Dashboard", "Organization") : View("Form", new SlotFormViewModel());

    private void Validate(SlotFormViewModel m)
    {
        if (m.AppointmentDate is { } d && d < DateOnly.FromDateTime(DateTime.UtcNow))
            ModelState.AddModelError(nameof(m.AppointmentDate), "The date cannot be in the past.");
        if (m.StartTime != null && m.EndTime != null && m.EndTime <= m.StartTime)
            ModelState.AddModelError(nameof(m.EndTime), "End time must be after the start time.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SlotFormViewModel m)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        Validate(m);
        if (!ModelState.IsValid) return View("Form", m);
        var now = DateTime.UtcNow;
        db.AppointmentSlots.Add(new AppointmentSlot
        {
            OrganizationID = org.OrganizationID, AppointmentDate = m.AppointmentDate!.Value, StartTime = m.StartTime!.Value, EndTime = m.EndTime!.Value,
            Capacity = m.Capacity, AvailableCapacity = m.Capacity, SlotStatus = SlotStatus.Available, CreatedAt = now, UpdatedAt = now
        });
        await db.SaveChangesAsync();
        TempData["Success"] = "Slot created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        var s = await db.AppointmentSlots.AsNoTracking().FirstOrDefaultAsync(x => x.SlotID == id && x.OrganizationID == org.OrganizationID);
        if (s == null) return NotFound();
        return View("Form", new SlotFormViewModel { SlotID = s.SlotID, AppointmentDate = s.AppointmentDate, StartTime = s.StartTime, EndTime = s.EndTime, Capacity = s.Capacity });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SlotFormViewModel m)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        var s = await db.AppointmentSlots.Include(x => x.Appointments).FirstOrDefaultAsync(x => x.SlotID == id && x.OrganizationID == org.OrganizationID);
        if (s == null) return NotFound();
        Validate(m);
        var booked = s.Appointments.Count(a => Active(a.AppointmentStatus));
        if (m.Capacity < booked) ModelState.AddModelError(nameof(m.Capacity), $"{booked} booking(s) already exist. Capacity cannot be lower.");
        if (!ModelState.IsValid) { m.SlotID = id; return View("Form", m); }

        var moved = s.AppointmentDate != m.AppointmentDate || s.StartTime != m.StartTime;
        s.AppointmentDate = m.AppointmentDate!.Value; s.StartTime = m.StartTime!.Value; s.EndTime = m.EndTime!.Value;
        s.Capacity = m.Capacity; s.AvailableCapacity = m.Capacity - booked; s.UpdatedAt = DateTime.UtcNow;
        if (s.SlotStatus != SlotStatus.Inactive) s.SlotStatus = s.AvailableCapacity == 0 ? SlotStatus.Full : SlotStatus.Available;
        if (moved)
            foreach (var a in s.Appointments.Where(a => Active(a.AppointmentStatus)))
                notes.ToUser(a.UserID, "Appointment time changed", $"{org.OrganizationName} moved your appointment to {s.AppointmentDate:dd/MM} at {s.StartTime:HH\\:mm}.", "AppointmentUpdated");
        await db.SaveChangesAsync();
        TempData["Success"] = "Slot updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        var s = await db.AppointmentSlots.Include(x => x.Appointments).FirstOrDefaultAsync(x => x.SlotID == id && x.OrganizationID == org.OrganizationID);
        if (s == null) return NotFound();
        if (s.SlotStatus == SlotStatus.Inactive) s.SlotStatus = s.AvailableCapacity == 0 ? SlotStatus.Full : SlotStatus.Available;
        else if (s.Appointments.Any(a => Active(a.AppointmentStatus)))
        { TempData["Error"] = "This slot has active bookings. Cancel them first, then deactivate it."; return RedirectToAction(nameof(Index)); }
        else s.SlotStatus = SlotStatus.Inactive;
        s.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // Booking workflow: Pending -> Confirmed -> Completed / No-Show, or Cancelled (FR-101)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int appointmentId, AppointmentStatus status)
    {
        var org = await orgs.GetApprovedAsync(User);
        if (org == null) return RedirectToAction("Dashboard", "Organization");
        var a = await db.Appointments.Include(x => x.Slot).FirstOrDefaultAsync(x => x.AppointmentID == appointmentId && x.Slot.OrganizationID == org.OrganizationID);
        if (a == null) return NotFound();
        var ok = (a.AppointmentStatus, status) switch
        {
            (AppointmentStatus.Pending, AppointmentStatus.Confirmed) => true,
            (AppointmentStatus.Pending, AppointmentStatus.Cancelled) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.Completed) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.NoShow) => true,
            (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled) => true,
            _ => false
        };
        if (!ok) { TempData["Error"] = "That status change is not allowed."; return RedirectToAction(nameof(Index)); }

        await using var tx = await db.Database.BeginTransactionAsync();
        a.AppointmentStatus = status; a.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (status == AppointmentStatus.Cancelled) await SlotCapacity.ReleaseAsync(db, a.SlotID);
        notes.ToUser(a.UserID, $"Appointment {Extensions.Ui.Label(status).ToLower()}",
            $"Your appointment at {org.OrganizationName} on {a.Slot.AppointmentDate:dd/MM} at {a.Slot.StartTime:HH\\:mm} is now {Extensions.Ui.Label(status).ToLower()}. The facility performs the medical assessment.", "AppointmentUpdated");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
