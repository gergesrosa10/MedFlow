using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace MedFlow.ViewComponents;

public record NavItem(string Label, string Controller, string Action, string[] Match, int Badge = 0);
public record NavModel(string RoleLabel, string DisplayName, List<NavItem> Items);

public class NavViewComponent(ApplicationDbContext db, UserManager<ApplicationUser> users, CurrentOrganization orgs) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var principal = UserClaimsPrincipal;
        var userId = int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await users.FindByIdAsync(userId.ToString());
        var name = user?.FullName ?? "";

        if (principal.IsInRole("Admin"))
            return View(new NavModel("Admin", name, [
                new("Approvals", "Admin", "Approvals", ["Admin:Approvals"]),
                new("Reports", "AdminUsers", "Reports", ["AdminUsers:Reports"]),
                new("Facilities", "Admin", "Facilities", ["Admin:Facilities"]),
                new("Users", "AdminUsers", "Index", ["AdminUsers:Index"])]));

        if (principal.IsInRole("Organization"))
        {
            var org = await orgs.GetAsync(principal);
            var unread = org == null ? 0 : await db.Notifications.CountAsync(n => n.OrganizationID == org.OrganizationID && !n.IsRead);
            return View(new NavModel("Organization", org?.OrganizationName ?? name, [
                new("Dashboard", "Organization", "Dashboard", ["Organization"]),
                new("Inventory", "Inventory", "Index", ["Inventory"]),
                new("Requests", "OrgRequest", "Index", ["OrgRequest"]),
                new("Appointments", "Slots", "Index", ["Slots"]),
                new("Alerts", "Notification", "Index", ["Notification"], unread)]));
        }

        var mine = await db.Notifications.CountAsync(n => n.UserID == userId && !n.IsRead);
        return View(new NavModel("Individual", name, [
            new("Home", "Home", "Index", ["Home"]),
            new("Requests", "Request", "MyRequests", ["Request"]),
            new("Donate", "DonorResponse", "AvailableRequests", ["DonorResponse", "DonorProfile", "Appointment"]),
            new("Alerts", "Notification", "Index", ["Notification"], mine),
            new("Profile", "Account", "Profile", ["Account"])]));
    }
}
