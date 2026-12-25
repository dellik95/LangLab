using LangLab.Billing.Domain.Enums;
using System.Diagnostics;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Billing.Infrastructure.Outbox;

public sealed class BillingPlanWorker(IServiceScopeFactory scopes, ILogger<BillingPlanWorker> logger) : BackgroundService
{
    private const int BatchSize = 32;
    private const int CancellationBatchSize = 4;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Billing plan batch failed with {ErrorType}. Retrying on the next tick", ex.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        List<Guid> pending;
        List<Guid> cancellations;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
            var expired = await db.Subscriptions.AsNoTracking()
                .Where(s => s.Status == SubscriptionStatus.PastDue && s.GracePeriodEndUtc <= now &&
                    s.GraceExpiredAtUtc == null && s.CancellationRequestId == null)
                .OrderBy(s => s.GracePeriodEndUtc).Select(s => s.Id).Take(BatchSize).ToArrayAsync(ct);
            foreach (var id in expired) await ExpireGraceAsync(id, now, ct);
            cancellations = await db.Subscriptions.AsNoTracking()
                .Where(s => s.CancellationRequestId != null && s.NextCancellationAttemptUtc <= now)
                .OrderBy(s => s.NextCancellationAttemptUtc).Select(s => s.Id).Take(CancellationBatchSize).ToListAsync(ct);
            pending = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.Type == BillingPlanMessages.Type && m.ProcessedAtUtc == null
                    && !EF.Property<bool>(m, BillingPlanMessages.Review)
                    && (EF.Property<DateTimeOffset?>(m, BillingPlanMessages.NextAttempt) == null
                        || EF.Property<DateTimeOffset?>(m, BillingPlanMessages.NextAttempt) <= now))
                .OrderBy(m => m.OccurredAtUtc).ThenBy(m => m.Id)
                .Select(m => m.Id).Take(BatchSize).ToListAsync(ct);

        }

        var delivered = 0;
        foreach (var id in pending)
        {
            ct.ThrowIfCancellationRequested();
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                var dispatcher = scope.ServiceProvider.GetRequiredService<IBillingPlanDispatcher>();
                if (await dispatcher.TryDeliverAsync(id, ct)) delivered++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Billing plan message {MessageId} deferred after {ErrorType}", id, ex.GetType().Name);
            }
        }

        if (pending.Count > 0)
            logger.LogInformation("Confirmed {Count} of {Total} billing messages in {Duration} ms",
                delivered, pending.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        foreach (var id in cancellations)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ConfirmCancellationCommandHandler>().HandleAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Cancellation {Id} needs reconciliation after {Error}", id, ex.GetType().Name);
            }
        }
        return delivered;
    }

    private async Task ExpireGraceAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPaymentStore>();
        var sub = await repository.FindSubscriptionByIdAsync(id, ct);
        if (sub is null || !sub.ExpireGrace(now)) return;
        await repository.StagePlanChangeAsync(id, Guid.CreateVersion7(), now, ct);
        await repository.TrySaveSettlementAsync(ct);
    }
}
