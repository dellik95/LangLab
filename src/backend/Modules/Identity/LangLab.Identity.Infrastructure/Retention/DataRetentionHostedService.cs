using System.Diagnostics;
using System.Diagnostics.Metrics;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Privacy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Retention;

public sealed class DataRetentionCoordinator(
    IEnumerable<IDataRetentionHandler> handlers,
    IOptions<DataRetentionPolicyOptions> policyOptions,
    IClock clock,
    ILogger<DataRetentionCoordinator> logger)
{
    private static readonly Meter RetentionMeter = new("LangLab.Privacy.Retention", "1.0.0");
    private static readonly Counter<long> PurgedRecordsCounter = RetentionMeter.CreateCounter<long>("langlab.retention.purged_records");

    public async Task<IReadOnlyList<DataPurgeResult>> RunPurgeCycleAsync(
        DateTimeOffset? asOfUtc = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = asOfUtc ?? clock.UtcNow;
        var policy = policyOptions.Value;
        var results = new List<DataPurgeResult>();

        foreach (var handler in handlers)
        {
            var result = await handler.PurgeExpiredDataAsync(policy, nowUtc, cancellationToken);
            results.Add(result);

            var tags = new TagList { { "module", result.ModuleName } };
            if (result.RecordsDeleted > 0)
            {
                PurgedRecordsCounter.Add(result.RecordsDeleted, tags);
            }
            if (result.RecordsAnonymized > 0)
            {
                PurgedRecordsCounter.Add(result.RecordsAnonymized, tags);
            }

            logger.LogInformation(
                "Retention purge completed: module={Module} deleted={Deleted} anonymized={Anonymized}",
                result.ModuleName,
                result.RecordsDeleted,
                result.RecordsAnonymized);
        }

        return results;
    }
}

public sealed class DataRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<DataRetentionPolicyOptions> policyOptions,
    ILogger<DataRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromHours(Math.Clamp(policyOptions.Value.PurgeIntervalHours, 1, 168));
        using var timer = new PeriodicTimer(interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var coordinator = scope.ServiceProvider.GetRequiredService<DataRetentionCoordinator>();
                await coordinator.RunPurgeCycleAsync(cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Scheduled GDPR data retention purge failed.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
