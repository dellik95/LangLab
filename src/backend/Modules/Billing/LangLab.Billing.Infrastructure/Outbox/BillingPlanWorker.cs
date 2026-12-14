using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Gateways;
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
        List<Guid> legacy;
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
        foreach (var id in cancellations)
        {
            try
            {
                await ConfirmCancellationAsync(id, ct);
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
        var repository = scope.ServiceProvider.GetRequiredService<IBillingRepository>();
        var sub = await repository.FindSubscriptionByIdAsync(id, ct);
        if (sub is null || !sub.ExpireGrace(now)) return;
        await repository.StagePlanChangeAsync(id, Guid.CreateVersion7(), now, ct);
        await repository.TrySaveSettlementAsync(ct);
    }

    private async Task ConfirmCancellationAsync(Guid id, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var repository = services.GetRequiredService<IBillingRepository>();
        var sub = await repository.FindSubscriptionByIdAsync(id, ct);
        var now = services.GetRequiredService<IClock>().UtcNow;
        if (sub?.CancellationRequestId is null || sub.NextCancellationAttemptUtc is not { } due || due > now) return;

        // Advance the due date before I/O. Only the optimistic winner contacts the gateway.
        sub.ScheduleCancellationRetry(now);
        if (!await repository.TrySaveSettlementAsync(ct)) return;
        var customer = await repository.FindCustomerByUserIdAsync(sub.UserId, ct);
        if (sub.Provider == BillingProviders.Stripe && customer is { Provider: BillingProviders.Stripe, ExternalCustomerId: { } customerId } &&
            services.GetRequiredService<IPaymentGateway>() is StripePaymentGateway stripe &&
            await stripe.ConfirmDeletionCancellationAsync(sub.ExternalSubscriptionId, customerId, ct))
        {
            sub.CancelImmediately(now);
            await repository.TrySaveSettlementAsync(ct);
        }
        else
        {
            logger.LogWarning("Provider has not confirmed cancellation of subscription {Id} on attempt {Attempt}",
                id, sub.CancellationAttempts);
        }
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
