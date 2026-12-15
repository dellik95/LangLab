using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Infrastructure.Retrieval;

internal sealed class KnowledgeVectorWorker(IServiceScopeFactory scopes, KnowledgeVectorStoreOptions options, ILogger<KnowledgeVectorWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private const int BatchSize = KnowledgeVectorDelivery.PageSize;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        Guid? cursor = null;
        Guid? auditCursor = null;
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var repository = scope.ServiceProvider.GetRequiredService<IKnowledgeRepository>();
                    var delivery = scope.ServiceProvider.GetRequiredService<KnowledgeVectorDelivery>();
                    var batch = await repository.GetPendingVectorsAsync(null, cursor, BatchSize, stoppingToken);
                    cursor = batch.Count < BatchSize ? null : batch[^1].Id;
                    foreach (var group in batch.GroupBy(c => c.LessonId))
                    {
                        try
                        {
                            await delivery.ApplyAsync(group.ToArray(), stoppingToken);
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            logger.LogWarning("Vector synchronization for lesson {Id} failed with {Type}", group.Key, ex.GetType().Name);
                            // A failed acknowledgement must never be flushed with the next lesson.
                            cursor = group.First().Id;
                            break;
                        }
                    }

                    var audit = await delivery.ReconcilePageAsync(auditCursor, stoppingToken, options.RepairIndexDrift);
                    auditCursor = audit.Next;
                    if (audit.Differences > 0)
                        logger.LogWarning("Found {Count} divergent knowledge vectors. Repairs enabled {Repair}",
                            audit.Differences, options.RepairIndexDrift);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Knowledge retry scan failed with {Type}", ex.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
