using System.Diagnostics;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Knowledge.Infrastructure.Retrieval;

internal sealed class KnowledgeCatalogWorker(IServiceScopeFactory scopes, IOptions<KnowledgeVectorStoreOptions> settings,
    ILogger<KnowledgeCatalogWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = settings.Value;
        if (!options.SyncCatalog) return;
        using var timer = new PeriodicTimer(options.SyncInterval);
        try
        {
            do
            {
                var started = Stopwatch.GetTimestamp();
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var handler = scope.ServiceProvider.GetRequiredService<KnowledgeReindexHandler>();
                    var result = await handler.HandleAsync(stoppingToken);
                    logger.LogDebug("Compared {Lessons} published lessons in {Elapsed}, archived {Archived}",
                        result.IndexedLessons, Stopwatch.GetElapsedTime(started), result.ArchivedLessons);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Knowledge catalog sync failed ({Type}), retry on next tick ({Interval})",
                        ex.GetType().Name, options.SyncInterval);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
