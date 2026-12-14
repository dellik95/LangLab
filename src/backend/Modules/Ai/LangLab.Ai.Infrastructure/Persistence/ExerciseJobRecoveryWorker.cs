using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class ExerciseJobRecoveryWorker(IServiceScopeFactory scopes, ILogger<ExerciseJobRecoveryWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try { await RunOnceAsync(stoppingToken); }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Exercise generation recovery scan failed with {ErrorType}", ex.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        Guid[] ids;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AiDbContext>();
            var cutoff = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow - AiLimits.ReservationLifetime;
            ids = await db.GenerationJobs.AsNoTracking()
                .Where(j => j.Status == GenerationJobStatus.Pending && j.CreatedAtUtc < cutoff && !j.Exercises.Any())
                .OrderBy(j => j.CreatedAtUtc).ThenBy(j => j.Id)
                .Select(j => j.Id).Take(AiLimits.ReservationCleanupBatch).ToArrayAsync(ct);
        }

        var recovered = 0;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                if (await scope.ServiceProvider.GetRequiredService<ExerciseJobRecovery>().RecoverAsync(id, ct)) recovered++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Exercise generation {JobId} could not be recovered due to {ErrorType}", id, ex.GetType().Name);
            }
        }
        if (ids.Length > 0) logger.LogInformation("Finalized {Count} stale exercise jobs", recovered);
        return recovered;
    }
}
