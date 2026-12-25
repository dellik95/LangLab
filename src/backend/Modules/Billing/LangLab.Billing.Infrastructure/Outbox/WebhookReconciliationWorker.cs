using System.Diagnostics;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LangLab.Billing.Infrastructure.Outbox;

public sealed class WebhookReconciliationWorker(
    IServiceScopeFactory scopes, ILogger<WebhookReconciliationWorker> logger) : BackgroundService
{
    private const int BatchSize = 16;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(10);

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
                    logger.LogWarning("Billing reconciliation scan failed with {ErrorType}", ex.GetType().Name);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        string[] due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var now = scope.ServiceProvider.GetRequiredService<IClock>().UtcNow;
            due = await db.WebhookEvents.AsNoTracking()
                .Where(e => e.Provider == BillingProviders.Stripe && e.Status == BillingWebhookEvent.PendingReconciliation
                    && !e.RequiresReview && (e.NextReconciliationAtUtc == null || e.NextReconciliationAtUtc <= now))
                .OrderBy(e => e.NextReconciliationAtUtc).ThenBy(e => e.Id)
                .Select(e => e.ExternalEventId).Take(BatchSize).ToArrayAsync(ct);
        }

        var resolved = 0;
        foreach (var eventId in due)
        {
            ct.ThrowIfCancellationRequested();
            await using var scope = scopes.CreateAsyncScope();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(AttemptTimeout);
            try
            {
                var handler = scope.ServiceProvider.GetRequiredService<ReconcileStripeEventCommandHandler>();
                var result = await handler.HandleAsync(eventId, timeout.Token);
                if (result == ReconciliationResult.Resolved) resolved++;
                if (result == ReconciliationResult.Review)
                    logger.LogWarning("A billing receipt requires manual reconciliation");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Billing reconciliation attempt failed with {ErrorType}", ex.GetType().Name);
            }
        }
        if (due.Length > 0)
            logger.LogInformation("Reconciled {Resolved} of {Due} billing events in {Duration} ms",
                resolved, due.Length, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return resolved;
    }
}
