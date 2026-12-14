using System.Diagnostics;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Payments;
using LangLab.Billing.Domain.Entities;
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
        List<Guid> legacy;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
            pending = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.Type == BillingPlanMessages.Type && m.ProcessedAtUtc == null
                    && !EF.Property<bool>(m, BillingPlanMessages.Review)
                    && (EF.Property<DateTimeOffset?>(m, BillingPlanMessages.NextAttempt) == null
                        || EF.Property<DateTimeOffset?>(m, BillingPlanMessages.NextAttempt) <= now))
                .OrderBy(m => m.OccurredAtUtc).ThenBy(m => m.Id)
                .Select(m => m.Id).Take(BatchSize).ToListAsync(ct);

            // Recover receipts written before the transactional outbox was deployed.
            legacy = await db.WebhookEvents.AsNoTracking()
                .Where(e => e.Status == BillingWebhookEvent.PendingPlanSync && e.PendingPlanSubscriptionId != null
                    && !db.OutboxMessages.Any(m => m.Id == e.Id))
                .OrderBy(e => e.ProcessedAtUtc).ThenBy(e => e.Id)
                .Select(e => e.Id).Take(BatchSize).ToListAsync(ct);
        }

        var delivered = 0;
        foreach (var id in pending.Concat(legacy))
        {
            ct.ThrowIfCancellationRequested();
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                if (legacy.Contains(id) && !await RecoverAsync(scope.ServiceProvider, id, ct)) continue;
                var dispatcher = scope.ServiceProvider.GetRequiredService<IBillingPlanDispatcher>();
                if (await dispatcher.TryDeliverAsync(id, ct)) delivered++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Billing plan message {MessageId} deferred after {ErrorType}", id, ex.GetType().Name);
            }
        }

        if (pending.Count + legacy.Count > 0)
            logger.LogInformation("Confirmed {Count} of {Total} billing messages in {Duration} ms",
                delivered, pending.Count + legacy.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return delivered;
    }

    private static async Task<bool> RecoverAsync(IServiceProvider services, Guid id, CancellationToken ct)
    {
        var db = services.GetRequiredService<BillingDbContext>();
        var receipt = await db.WebhookEvents.FindAsync([id], ct);
        if (receipt?.PendingPlanSubscriptionId is not { } subId) return false;
        var repository = services.GetRequiredService<IBillingRepository>();
        var subscription = await repository.FindSubscriptionByIdAsync(subId, ct);
        if (subscription is null || subscription.Provider != receipt.Provider)
        {
            // No safe plan can be inferred from this legacy receipt.
            receipt.RequireReconciliation();
        }
        else
        {
            await repository.StagePlanChangeAsync(subId, id, services.GetRequiredService<IClock>().UtcNow, ct);
        }
        return await repository.TrySaveSettlementAsync(ct) && subscription?.Provider == receipt.Provider;
    }
}
