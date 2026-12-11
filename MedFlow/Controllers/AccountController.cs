using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.Services;
using MedFlow.ViewModels.Account;

namespace MedFlow.Controllers;

public class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    ApplicationDbContext db, NotificationService notes, IWebHostEnvironment env) : Controller
{
    [HttpGet] public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel m)
    {
        var isOrg = m.AccountType is "Hospital" or "BloodBank";
        if (m.AccountType != "Individual" && !isOrg) ModelState.AddModelError(nameof(m.AccountType), "Choose an account type.");
        if (isOrg)
        {
            if (string.IsNullOrWhiteSpace(m.OrganizationName)) ModelState.AddModelError(nameof(m.OrganizationName), "Organization name is required.");
            if (string.IsNullOrWhiteSpace(m.Address)) ModelState.AddModelError(nameof(m.Address), "Address is required.");
            if (string.IsNullOrWhiteSpace(m.City)) ModelState.AddModelError(nameof(m.City), "City is required.");
            if (string.IsNullOrWhiteSpace(m.LicenseNumber)) ModelState.AddModelError(nameof(m.LicenseNumber), "License number is required for approval.");
        }
        if (!ModelState.IsValid) return View(m);

        await using var tx = await db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var user = new ApplicationUser { FullName = m.FullName.Trim(), Email = m.Email.Trim(), UserName = m.Email.Trim(), CreatedAt = now, UpdatedAt = now };
        var result = await users.CreateAsync(user, m.Password);
        if (!result.Succeeded) return Errors(result, m);
        await users.AddToRoleAsync(user, isOrg ? "Organization" : "Individual");

        if (isOrg)
        {
            var name = m.OrganizationName!.Trim();
            var type = m.AccountType == "Hospital" ? OrganizationType.Hospital : OrganizationType.BloodBank;
            // Reuse an existing unregistered directory entry with the same name, otherwise add a new one.
            var facility = await db.MedicalFacilities.FirstOrDefaultAsync(f => f.FacilityName == name && !f.IsRegisteredOnPlatform);
            facility ??= db.MedicalFacilities.Add(new MedicalFacility
            {
                FacilityName = name, Address = m.Address!.Trim(), Location = m.City!.Trim(),
                FacilityType = type == OrganizationType.Hospital ? FacilityType.Hospital : FacilityType.BloodBank,
                IsRegisteredOnPlatform = false, FacilityStatus = FacilityStatus.Active
            }).Entity;
            var org = new Organization
            {
                OrganizationName = name, OrganizationType = type, Email = user.Email!, Address = m.Address!.Trim(),
                LicenseNumber = m.LicenseNumber!.Trim(), Facility = facility,
                VerificationStatus = VerificationStatus.Pending, OrganizationStatus = OrganizationStatus.Active
            };
            db.Organizations.Add(org);
            db.OrganizationUsers.Add(new OrganizationUser { Organization = org, User = user, OrganizationRole = "Owner" });
            db.HospitalPublicSettings.Add(new HospitalPublicSettings
            {
                Organization = org, ShowOrganizationName = true, ShowLocation = true, ShowBloodTypes = true,
                ShowExactQuantities = false, ShowAvailabilityStatus = true, ShowAppointmentAvailability = true, UpdatedAt = now
            });
            foreach (var admin in await users.GetUsersInRoleAsync("Admin"))
                notes.ToUser(admin.Id, "New organization registration", $"{name} submitted a registration for review.", "OrganizationRegistered");
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();

        TempData["Message"] = isOrg
            ? "Registration submitted. Your organization account is activated after admin approval."
            : "Account created. You can sign in now.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet] public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel m, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email);
        if (user != null && user.AccountStatus != AccountStatus.Active)
        {
            ModelState.AddModelError("", "This account is suspended or deactivated. Contact an administrator.");
            return View(m);
        }
        if (user != null)
        {
            var result = await signIn.PasswordSignInAsync(user, m.Password, m.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
            {
                if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
                if (await users.IsInRoleAsync(user, "Admin")) return RedirectToAction("Approvals", "Admin");
                if (await users.IsInRoleAsync(user, "Organization")) return RedirectToAction("Dashboard", "Organization");
                return RedirectToAction("Index", "Home");
            }
            if (result.IsLockedOut)
            {
                ModelState.AddModelError("", "Too many attempts. Try again in a few minutes.");
                return View(m);
            }
        }
        ModelState.AddModelError("", "Email or password is incorrect.");
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    public IActionResult AccessDenied() => View();

    [HttpGet] public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email);
        // No email sender is configured yet: the reset link is shown on screen in Development only.
        if (user != null && env.IsDevelopment())
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            TempData["DevLink"] = Url.Action(nameof(ResetPassword), new { email = m.Email, token });
        }
        TempData["Message"] = "If the account exists, a reset link was created.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet] public IActionResult ResetPassword(string email, string token) =>
        View(new ResetPasswordViewModel { Email = email, Token = token });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email);
        if (user != null)
        {
            var result = await users.ResetPasswordAsync(user, m.Token, m.Password);
            if (!result.Succeeded) return Errors(result, m);
        }
        TempData["Message"] = "Password updated.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        return View(new ProfileViewModel { FullName = user!.FullName, Email = user.Email });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel m)
    {
        var user = (await users.GetUserAsync(User))!;
        m.Email = user.Email;
        if (!ModelState.IsValid) return View(m);
        user.FullName = m.FullName.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        await users.UpdateAsync(user);
        TempData["Success"] = "Profile saved.";
        return RedirectToAction(nameof(Profile));
    }

    private IActionResult Errors(IdentityResult result, object model)
    {
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        return View(model);
    }
}
