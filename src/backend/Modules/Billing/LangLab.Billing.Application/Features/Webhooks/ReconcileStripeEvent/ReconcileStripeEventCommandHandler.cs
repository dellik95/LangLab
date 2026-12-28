using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;

/// <summary>Only a previously accepted receipt can be reconciled. The external payload comes from Stripe.</summary>
public sealed class ReconcileStripeEventCommandHandler(
    IPaymentStore store, IStripeEventSource events, PaymentSettlement settlement, IClock clock)
{
    public async Task<ReconciliationResult> HandleAsync(string eventId, CancellationToken ct)
    {
        var receipt = await store.FindWebhookEventAsync(BillingProviders.Stripe, eventId, ct);
        if (receipt is null || receipt.ExternalEventId != eventId || receipt.Provider != BillingProviders.Stripe
            || !receipt.TryScheduleReconciliation(clock.UtcNow) || !await store.TrySaveSettlementAsync(ct))
            return ReconciliationResult.Skipped;

        // Only the optimistic winner contacts Stripe. A timeout leaves the persisted backoff in place.
        var payload = await events.RetrieveAsync(eventId, ct);
        var data = payload?.Child(WebhookFields.Data).Child(WebhookFields.Object) ?? default;
        if (payload is null || payload.Value.Text(WebhookFields.Id) != eventId
            || payload.Value.Text(WebhookFields.Type) != receipt.EventType
            || data.ValueKind != System.Text.Json.JsonValueKind.Object
            || receipt.SignedObjectHash is { } hash && WebhookFingerprint.ForObject(data) != hash)
        {
            receipt.FlagForReview();
        }
        else
        {
            var processor = new PaymentWebhookProcessor(store, settlement, clock.UtcNow);
            await processor.ApplyAsync(receipt, data, ct);
        }

        // Reuse the same receipt and outbox identity as a concurrent signed redelivery.
        if (!await settlement.CommitAsync(receipt.PendingPlanSubscriptionId, receipt.Id, ct))
            return ReconciliationResult.Skipped;

        if (receipt.Status == BillingWebhookEvent.PendingPlanSync)
            await settlement.DeliverAsync(receipt.Id, ct);
        if (receipt.Status != BillingWebhookEvent.PendingReconciliation) return ReconciliationResult.Resolved;
        return receipt.RequiresReview ? ReconciliationResult.Review : ReconciliationResult.Deferred;
    }
}
