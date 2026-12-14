using System.Diagnostics;
using System.Diagnostics.Metrics;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Retention;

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
