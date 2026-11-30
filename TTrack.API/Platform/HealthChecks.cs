using Microsoft.Extensions.Diagnostics.HealthChecks;
using TTrack.API.Platform.Data;

namespace TTrack.API.Platform;

/// <summary>/health: the API is up and can reach its database.</summary>
public sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Cannot reach the database.");
}
