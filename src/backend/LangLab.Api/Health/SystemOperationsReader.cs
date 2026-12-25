using System.Data.Common;
using System.Diagnostics;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Content.Contracts;
using LangLab.Identity.Contracts;
using LangLab.Knowledge.Contracts;

namespace LangLab.Api.Health;

public sealed class SystemOperationsReader(
    IIdentityOperations identity,
    ICatalogStatistics catalog,
    IKnowledgeStatsReader knowledge,
    IEnumerable<IModuleDependencyHealthProbe> dependencyProbes,
    IClock clock)
{
    private const string Database = "SQL Server";

    public async Task<SystemHealthSnapshotDto> GetHealthAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var sql = await CheckDatabaseAsync(ct);
        var checks = new List<DependencyHealthDto> { sql };

        var probeBatches = await Task.WhenAll(dependencyProbes.Select(p => p.ProbeAsync(ct)));
        foreach (var item in probeBatches.SelectMany(batch => batch))
        {
            checks.Add(new(item.Name, item.Status, item.LatencyMs, item.Detail ?? string.Empty));
        }

        ct.ThrowIfCancellationRequested();
        var degraded = checks.Any(c => c.Status is HealthStatusValues.Unavailable
            or HealthStatusValues.Degraded or HealthStatusValues.Unconfigured);
        return new(degraded ? HealthStatusValues.Degraded : HealthStatusValues.Healthy, clock.UtcNow, checks);
    }

    private async Task<DependencyHealthDto> CheckDatabaseAsync(CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            if (await identity.CanConnectAsync(ct))
                return new(Database, HealthStatusValues.Healthy, timer.ElapsedMilliseconds, "Connected");
        }
        catch (Exception ex) when (ex is DbException or TimeoutException or InvalidOperationException)
        {
            // Diagnostics must not expose connection details or exception messages.
        }

        ct.ThrowIfCancellationRequested();
        return new(Database, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Connection failed");
    }

    public async Task<SystemStorageSnapshotDto> GetStorageAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var media = catalog.MeasureMediaStorage(ct);
        var identityCounts = await identity.GetCountsAsync(ct);
        var catalogCounts = await catalog.GetCountsAsync(ct);
        return new SystemStorageSnapshotDto(
            media.Bytes,
            media.Files,
            identityCounts.Users,
            catalogCounts.Courses,
            catalogCounts.Lessons,
            await knowledge.CountActiveKnowledgeChunksAsync(ct),
            identityCounts.AuditEntries,
            clock.UtcNow);
    }
}
