using System.Security.Claims;
using MedFlow.Data;
using MedFlow.Models;
using MedFlow.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Services;

/// <summary>Finds the organization the signed-in user belongs to (FR-59, FR-62, BR-05, BR-06).</summary>
public class CurrentOrganization(ApplicationDbContext db)
{
    private Organization? _org;
    private bool _loaded;

    public async Task<Organization?> GetAsync(ClaimsPrincipal user)
    {
        if (_loaded) return _org;
        _loaded = true;
        var idText = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(idText, out var userId)) return null;
        _org = await db.Organizations
            .Include(o => o.Facility)
            .Where(o => o.OrganizationUsers.Any(ou => ou.UserID == userId))
            .FirstOrDefaultAsync();
        return _org;
    }

    /// <summary>The organization, but only when approved and not suspended.</summary>
    public async Task<Organization?> GetApprovedAsync(ClaimsPrincipal user)
    {
        var org = await GetAsync(user);
        return org is { VerificationStatus: VerificationStatus.Approved, OrganizationStatus: OrganizationStatus.Active }
            ? org : null;
    }
}
