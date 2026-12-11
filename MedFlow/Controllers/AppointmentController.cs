using System.Security.Claims;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Appointment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Controllers;

// Donors book donation slots created by participating organizations (FR-91..FR-99).
[Authorize(Roles = "Individual")]
public class AppointmentController(ApplicationDbContext db, NotificationService notes) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Task<DonorProfile?> ActiveDonor() =>
        db.DonorProfiles.AsNoTracking().FirstOrDefaultAsync(d => d.UserID == UserId && d.DonorStatus == DonorStatus.Active);

    public async Task<IActionResult> Index()
    {
        var uid = UserId;
        var rows = await db.Appointments.AsNoTracking().Where(a => a.UserID == uid)
            .OrderByDescending(a => a.Slot.AppointmentDate).ThenByDescending(a => a.Slot.StartTime)
            .Select(a => new MyAppointmentRow
            {
                AppointmentID = a.AppointmentID, Organization = a.Slot.Organization.OrganizationName, Date = a.Slot.AppointmentDate,
                Start = a.Slot.StartTime, End = a.Slot.EndTime, Type = a.AppointmentType, Status = a.AppointmentStatus,
                RequestID = a.RequestID, RequestBloodType = a.Request == null ? null : a.Request.BloodType.BloodTypeName,
                NeededByDate = a.Request == null ? null : a.Request.NeededByDate,
                CanCancel = a.AppointmentStatus == AppointmentStatus.Pending || a.AppointmentStatus == AppointmentStatus.Confirmed
            }).ToListAsync();
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Book(int? organizationId, int? requestId, string? type)
    {
        if (await ActiveDonor() == null)
        {
            TempData["Error"] = "Create or activate your donor profile to book a donation slot.";
            return RedirectToAction("Index", "DonorProfile");
        }
        return View(await BuildAsync(new BookViewModel
        {
            OrganizationID = organizationId, RequestID = requestId, Type = requestId != null || type == "RequestBased" ? "RequestBased" : "General"
        }));
    }

    private async Task<BookViewModel> BuildAsync(BookViewModel vm)
    {
        var uid = UserId;
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var nowTime = TimeOnly.FromDateTime(now);

        // Requests this donor expressed interest in and that are still open (FR-93, FR-96)
        vm.Requests = await db.DonorResponses.AsNoTracking()
            .Where(d => d.DonorProfile.UserID == uid && d.ResponseStatus == DonorResponseStatus.Interested
                && (d.Request.RequestStatus == IndividualRequestStatus.Active || d.Request.RequestStatus == IndividualRequestStatus.PartiallyFulfilled)
                && d.Request.ExpiresAt > now)
            .Select(d => new SelectListItem(
                "Request #" + d.RequestID + " · " + d.Request.BloodType.BloodTypeName + " · " + d.Request.Facility.FacilityName,
                d.RequestID.ToString())).ToListAsync();

        // Only participating, approved organizations that publish appointment availability (FR-104, FR-91)
        var q = db.AppointmentSlots.AsNoTracking()
            .Where(s => s.SlotStatus == SlotStatus.Available && s.AvailableCapacity > 0
                && (s.AppointmentDate > today || (s.AppointmentDate == today && s.EndTime > nowTime))
                && s.Organization.VerificationStatus == VerificationStatus.Approved && s.Organization.OrganizationStatus == OrganizationStatus.Active
                && db.HospitalPublicSettings.Any(h => h.OrganizationID == s.OrganizationID && h.ShowAppointmentAvailability));
        if (vm.OrganizationID != null) q = q.Where(s => s.OrganizationID == vm.OrganizationID);
        vm.Slots = await q.OrderBy(s => s.AppointmentDate).ThenBy(s => s.StartTime).Take(60)
            .Select(s => new BookSlotRow
            {
                SlotID = s.SlotID, Organization = s.Organization.OrganizationName, City = s.Organization.Facility.Location,
                Date = s.AppointmentDate, Start = s.StartTime, End = s.EndTime, SpotsLeft = s.AvailableCapacity
            }).ToListAsync();
        return vm;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(int slotId, string type, int? requestId)
    {
        var donor = await ActiveDonor();
        if (donor == null) { TempData["Error"] = "You need an active donor profile."; return RedirectToAction("Index", "DonorProfile"); }
        var uid = UserId;
        var now = DateTime.UtcNow;
        Task<IActionResult> Fail(string message)
        {
            TempData["Error"] = message;
            return Task.FromResult<IActionResult>(RedirectToAction(nameof(Book), new { requestId, type }));
        }

        var isRequestBased = type == "RequestBased";
        if (isRequestBased)
        {
            if (requestId == null) return await Fail("Choose the request you are donating for.");
            var valid = await db.DonorResponses.AnyAsync(d => d.RequestID == requestId && d.DonorProfileID == donor.DonorProfileID
                && d.ResponseStatus == DonorResponseStatus.Interested
                && (d.Request.RequestStatus == IndividualRequestStatus.Active || d.Request.RequestStatus == IndividualRequestStatus.PartiallyFulfilled)
                && d.Request.ExpiresAt > now);
            if (!valid) return await Fail("Request-based donation needs an open request you expressed interest in.");
        }
        else requestId = null;   // general voluntary donation: RequestID stays NULL (BR-42)

        var slot = await db.AppointmentSlots.AsNoTracking().Include(s => s.Organization)
            .FirstOrDefaultAsync(s => s.SlotID == slotId);
        if (slot == null || slot.Organization.VerificationStatus != VerificationStatus.Approved || slot.Organization.OrganizationStatus != OrganizationStatus.Active)
            return await Fail("This slot is not available.");
        var slotStart = slot.AppointmentDate.ToDateTime(slot.StartTime);
        if (slot.SlotStatus != SlotStatus.Available || slotStart <= now) return await Fail("This slot is not available.");
        var already = await db.Appointments.AnyAsync(a => a.SlotID == slotId && a.UserID == uid
            && a.AppointmentStatus != AppointmentStatus.Cancelled);
        if (already) return await Fail("You already booked this slot.");

        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await SlotCapacity.TryReserveAsync(db, slotId)) return await Fail("Sorry, this slot just filled up.");
        db.Appointments.Add(new Appointment
        {
            SlotID = slotId, UserID = uid, DonorProfileID = donor.DonorProfileID, RequestID = requestId,
            AppointmentType = isRequestBased ? AppointmentType.RequestBasedDonation : AppointmentType.GeneralDonation,
            AppointmentStatus = AppointmentStatus.Pending, CreatedAt = now, UpdatedAt = now
        });
        notes.ToOrganization(slot.OrganizationID, "New donation booking",
            $"A donor booked the slot on {slot.AppointmentDate:dd/MM} at {slot.StartTime:HH\\:mm}. Please confirm it.", "AppointmentBooked");
        notes.ToUser(uid, "Booking received", $"Your booking at {slot.Organization.OrganizationName} on {slot.AppointmentDate:dd/MM} is waiting for confirmation.", "AppointmentBooked");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Success"] = "Slot booked. The facility will confirm it. Booking does not guarantee medical eligibility.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var uid = UserId;
        var a = await db.Appointments.Include(x => x.Slot).FirstOrDefaultAsync(x => x.AppointmentID == id && x.UserID == uid);
        if (a == null) return NotFound();
        if (a.AppointmentStatus is not (AppointmentStatus.Pending or AppointmentStatus.Confirmed))
        { TempData["Error"] = "This appointment can no longer be cancelled."; return RedirectToAction(nameof(Index)); }
        await using var tx = await db.Database.BeginTransactionAsync();
        a.AppointmentStatus = AppointmentStatus.Cancelled; a.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await SlotCapacity.ReleaseAsync(db, a.SlotID);
        notes.ToOrganization(a.Slot.OrganizationID, "Booking cancelled", $"A donor cancelled the booking on {a.Slot.AppointmentDate:dd/MM} at {a.Slot.StartTime:HH\\:mm}.", "AppointmentCancelled");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Success"] = "Appointment cancelled.";
        return RedirectToAction(nameof(Index));
    }
}
