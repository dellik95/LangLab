using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Knowledge.Infrastructure.Retrieval;

internal sealed class KnowledgeVectorWorker(IServiceScopeFactory scopes, IOptions<KnowledgeVectorStoreOptions> settings, ILogger<KnowledgeVectorWorker> logger)
    : BackgroundService
{
    private const int PageSize = KnowledgeVectorDelivery.PageSize;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = settings.Value;
        using var timer = new PeriodicTimer(options.SyncInterval);
        Guid? after = null;
        try
        {
            do
            {
                try
                {
                    await DeliverPendingAsync(stoppingToken);
                    do
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        var delivery = scope.ServiceProvider.GetRequiredService<KnowledgeVectorDelivery>();
                        var audit = await delivery.ReconcilePageAsync(after, stoppingToken, options.RepairIndexDrift);
                        after = audit.Next;
                        if (audit.Differences > 0)
                            logger.LogInformation("Found {Count} divergent vectors. Repairs enabled {Repair}",
                                audit.Differences, options.RepairIndexDrift);
                    } while (after != null && options.RepairIndexDrift);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Knowledge retry scan failed ({Type}), retry on next tick ({Interval})",
                        ex.GetType().Name, options.SyncInterval);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    private async Task DeliverPendingAsync(CancellationToken ct)
    {
        Guid? cursor = null;
        do
        {
            await using var page = scopes.CreateAsyncScope();
            var repository = page.ServiceProvider.GetRequiredService<IKnowledgeRepository>();
            var batch = await repository.GetPendingVectorsAsync(null, cursor, PageSize, ct);
            cursor = batch.Count < PageSize ? null : batch[^1].Id;
            foreach (var lessonId in batch.Select(c => c.LessonId).Distinct())
            {
                try
                {
                    // Discard the whole unit of work on a failed acknowledgement. Re-read before delivery.
                    await using var scope = scopes.CreateAsyncScope();
                    var delivery = scope.ServiceProvider.GetRequiredService<KnowledgeVectorDelivery>();
                    await delivery.DeliverAsync(lessonId, ct);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning("Vector synchronization for lesson {Id} failed with {Type}", lessonId, ex.GetType().Name);
                }
            }
        } while (cursor != null);
    }
}
