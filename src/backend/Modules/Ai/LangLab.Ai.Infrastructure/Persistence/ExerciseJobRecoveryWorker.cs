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
        await using var scan = scopes.CreateAsyncScope();
        var db = scan.ServiceProvider.GetRequiredService<AiDbContext>();
        var cutoff = scan.ServiceProvider.GetRequiredService<IClock>().UtcNow - AiLimits.ReservationLifetime;
        var pending = db.GenerationJobs.AsNoTracking()
            .Where(j => j.Status == GenerationJobStatus.Pending && j.CreatedAtUtc < cutoff && !j.Exercises.Any());
        var page = pending;
        var recovered = 0;
        while (true)
        {
            var batch = await page.OrderBy(j => j.CreatedAtUtc).ThenBy(j => j.Id)
                .Select(j => new { j.CreatedAtUtc, j.Id }).Take(AiLimits.ReservationCleanupBatch).ToArrayAsync(ct);
            foreach (var job in batch)
            {
                ct.ThrowIfCancellationRequested();
                await using var scope = scopes.CreateAsyncScope();
                try
                {
                    if (await scope.ServiceProvider.GetRequiredService<ExerciseJobRecovery>().RecoverAsync(job.Id, ct)) recovered++;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning("Exercise generation {JobId} could not be recovered due to {ErrorType}", job.Id, ex.GetType().Name);
                }
            }

            // Advance past unresolved jobs too, so one full page of live reservations cannot starve the rest.
            if (batch.Length < AiLimits.ReservationCleanupBatch) break;
            var last = batch[^1];
            page = pending.Where(j => j.CreatedAtUtc > last.CreatedAtUtc ||
                j.CreatedAtUtc == last.CreatedAtUtc && j.Id.CompareTo(last.Id) > 0);
        }
        if (recovered > 0) logger.LogInformation("Finalized {Count} stale exercise jobs", recovered);
        return recovered;
    }
}
