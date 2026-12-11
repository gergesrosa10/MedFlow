using MedFlow.Data;
using MedFlow.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace MedFlow.Services;

/// <summary>Expires old requests automatically (FR-28, BR-15).</summary>
public class RequestExpiryService(IServiceProvider services, ILogger<RequestExpiryService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var now = DateTime.UtcNow;
                await db.IndividualBloodRequests
                    .Where(r => r.ExpiresAt <= now && (r.RequestStatus == IndividualRequestStatus.Active
                        || r.RequestStatus == IndividualRequestStatus.Pending
                        || r.RequestStatus == IndividualRequestStatus.PartiallyFulfilled))
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.RequestStatus, IndividualRequestStatus.Expired), stoppingToken);
                await db.OrganizationBloodRequests
                    .Where(r => r.ExpiresAt <= now && (r.RequestStatus == OrganizationRequestStatus.Active
                        || r.RequestStatus == OrganizationRequestStatus.PartiallyFulfilled))
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.RequestStatus, OrganizationRequestStatus.Expired), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Request expiry run failed");
            }
            try { await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken); } catch (OperationCanceledException) { }
        }
    }
}
