using LangLab.Api.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LangLab.Api.Health;

public sealed class DatabaseReadinessHealthCheck(IdentityDbContext identityDbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await identityDbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("SQL Server is reachable.")
                : HealthCheckResult.Unhealthy("SQL Server connection check returned false.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"SQL Server is unavailable: {ex.GetType().Name}");
        }
    }
}

public sealed record DependencyHealthEntry(string Name, string Status, string? Description);

public sealed record ReadinessHealthResponse(
    string Status,
    DateTimeOffset TimestampUtc,
    IReadOnlyList<DependencyHealthEntry> Dependencies);

public sealed record HealthResponse(string Status, DateTimeOffset TimestampUtc);
