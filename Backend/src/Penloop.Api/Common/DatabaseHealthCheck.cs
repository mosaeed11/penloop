using Microsoft.Extensions.Diagnostics.HealthChecks;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Common;

/// <summary>Healthy when SQL Server answers. Says nothing else, since /health is open to the load balancer.</summary>
public sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("database unreachable");
}
