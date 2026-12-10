using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using MedFlow.ViewModels.Account;

namespace MedFlow.Controllers;

public class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    RoleManager<IdentityRole<int>> roles, IWebHostEnvironment env) : Controller
{
    [HttpGet] public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = new ApplicationUser { FullName = m.FullName, Email = m.Email, UserName = m.Email };
        var result = await users.CreateAsync(user, m.Password);
        if (!result.Succeeded) return Errors(result, m);

        if (!await roles.RoleExistsAsync("Individual"))
            await roles.CreateAsync(new IdentityRole<int>("Individual"));
        await users.AddToRoleAsync(user, "Individual");

        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        // No email sender yet: the link is shown on screen in Development only.
        if (env.IsDevelopment())
            TempData["DevLink"] = Url.Action(nameof(ConfirmEmail), new { userId = user.Id, token });
        TempData["Message"] = "Account created. Confirm your email, then sign in.";
        return RedirectToAction(nameof(Login));
    }

    public async Task<IActionResult> ConfirmEmail(int userId, string token)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user == null) return NotFound();
        var result = await users.ConfirmEmailAsync(user, token);
        TempData["Message"] = result.Succeeded ? "Email confirmed." : "Invalid or expired link.";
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
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email);
        if (user != null && user.AccountStatus == AccountStatus.Active)
        {
            var result = await signIn.PasswordSignInAsync(user, m.Password, m.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
                return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        }
        ModelState.AddModelError("", "Cannot sign in. Check your details and that your account is confirmed and active.");
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet] public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email);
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
        return View(new ProfileViewModel { FullName = user!.FullName });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Profile(ProfileViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = (await users.GetUserAsync(User))!;
        user.FullName = m.FullName;
        user.UpdatedAt = DateTime.UtcNow;
        await users.UpdateAsync(user);
        TempData["Message"] = "Profile saved.";
        return RedirectToAction(nameof(Profile));
    }

    private IActionResult Errors(IdentityResult result, object model)
    {
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
        return View(model);
    }
}
