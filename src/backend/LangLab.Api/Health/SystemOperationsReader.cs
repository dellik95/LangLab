using System.Data.Common;
using System.Diagnostics;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;
using LangLab.Content.Infrastructure.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Health;

public sealed class SystemOperationsReader(
    IIdentityOperations identity,
    ICatalogStatistics catalog,
    IAiOperations ai,
    OptionalDependencyChecks optional,
    IConfiguration config,
    IClock clock)
{
    private const string Database = "SQL Server";

    public async Task<SystemHealthSnapshotDto> GetHealthAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var sql = await CheckDatabaseAsync(ct);
        var checks = new List<DependencyHealthDto> { sql };
        checks.AddRange(await optional.ReadAsync(ct));
        if (sql.Status == HealthStatusValues.Healthy)
        {
            try
            {
                var providers = await ai.GetProviderStatusesAsync(ct);
                checks.AddRange(providers.Select(TranslationStatus));
            }
            catch (Exception ex) when (ex is DbException or TimeoutException)
            {
                checks.Add(new("Translation", HealthStatusValues.Unavailable, 0, "Provider status unavailable"));
            }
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

    private static DependencyHealthDto TranslationStatus(TranslationProviderStatus provider)
    {
        var state = provider switch
        {
            { Enabled: false } => HealthStatusValues.Disabled,
            { Configured: false } => HealthStatusValues.Unconfigured,
            { LastStatus: null or TranslationAttemptStatus.Pending } => HealthStatusValues.Configured,
            { LastStatus: TranslationAttemptStatus.Success } => HealthStatusValues.Healthy,
            _ => HealthStatusValues.Degraded
        };
        return new($"Translation · {provider.Name}", state, 0, state);
    }

    public async Task<SystemStorageSnapshotDto> GetStorageAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var mediaDir = LocalMediaStorageService.ResolveRootPath(config);
        long mediaBytes = 0;
        var mediaFiles = 0;
        if (Directory.Exists(mediaDir))
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            };
            foreach (var file in new DirectoryInfo(mediaDir).EnumerateFiles("*", options))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    mediaBytes += file.Length;
                    mediaFiles++;
                }
                catch (FileNotFoundException)
                {
                    // A concurrent media deletion won the race with enumeration.
                }
            }
        }

        var identityCounts = await identity.GetCountsAsync(ct);
        var catalogCounts = await catalog.GetCountsAsync(ct);
        return new SystemStorageSnapshotDto(
            mediaBytes,
            mediaFiles,
            identityCounts.Users,
            catalogCounts.Courses,
            catalogCounts.Lessons,
            await ai.CountActiveKnowledgeChunksAsync(ct),
            identityCounts.AuditEntries,
            clock.UtcNow);
    }
}
