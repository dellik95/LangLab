using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application.Payments;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Webhooks;

public sealed class PaymentWebhookHandler(
    IBillingRepository repository,
    IPaymentGateway paymentGateway,
    IClock clock,
    PaymentSettlement settlement)
{
    public async Task<Outcome<WebhookHandleResultDto>> HandleAsync(
        string provider,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(provider, paymentGateway.ProviderName, StringComparison.OrdinalIgnoreCase)
            || !paymentGateway.VerifyWebhookSignature(rawPayload, signatureHeader))
        {
            return (DomainFailure)new UnauthorizedFailure(BillingErrorCodes.InvalidWebhookSignature, "Invalid webhook provider or signature.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawPayload);
        }
        catch (JsonException)
        {
            return (DomainFailure)ValidationFailure.ForField("payload", "Malformed webhook JSON.");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var eventId = root.Text("id");
            var eventType = root.Text("type");
            if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 128 || eventId != eventId.Trim()
                || string.IsNullOrWhiteSpace(eventType) || eventType.Length > 100 || eventType != eventType.Trim())
            {
                return (DomainFailure)ValidationFailure.ForField("payload", "Webhook must include valid 'id' and 'type'.");
            }

            provider = paymentGateway.ProviderName;
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawPayload)));
            var receipt = await repository.FindWebhookEventAsync(provider, eventId, cancellationToken);
            if (receipt is null)
            {
                receipt = BillingWebhookEvent.Create(provider, eventId, eventType, hash, clock.UtcNow);
                await repository.AddWebhookEventAsync(receipt, cancellationToken);
            }
            else if (receipt.ExternalEventId != eventId || receipt.EventType != eventType || receipt.PayloadHash != hash)
            {
                return (DomainFailure)new ConflictFailure(BillingErrorCodes.WebhookConflict, "Event ID already received with another payload.");
            }
            else if (receipt.Status == BillingWebhookEvent.Processed)
            {
                return Duplicate(eventType);
            }

            if (receipt.Status == BillingWebhookEvent.PendingReconciliation)
            {
                var data = root.TryGetProperty("data", out var envelope) ? envelope.Child("object") : root;
                var processor = new PaymentWebhookProcessor(repository, settlement, clock.UtcNow, paymentGateway.IsDevMode);
                await processor.ApplyAsync(receipt, data, cancellationToken);

                // Receipt, subscription and financial documents commit together. Only the winner
                // of this optimistic write may start plan delivery for a new transition.
                if (!await repository.TrySaveSettlementAsync(cancellationToken))
                {
                    return await ResolveConflictAsync(receipt, cancellationToken);
                }
            }

            if (receipt.PendingPlanSubscriptionId is { } subscriptionId)
            {
                var subscription = await repository.FindSubscriptionByIdAsync(subscriptionId, cancellationToken);
                if (subscription is null || subscription.Provider != provider)
                {
                    return (DomainFailure)new ConflictFailure(BillingErrorCodes.WebhookConflict, "Plan sync requires a linked subscription.");
                }

                await settlement.SyncPlanAsync(subscription, cancellationToken);
                receipt.MarkProcessed(clock.UtcNow);
                if (!await repository.TrySaveSettlementAsync(cancellationToken))
                {
                    return await ResolveConflictAsync(receipt, cancellationToken);
                }
            }

            return new WebhookHandleResultDto(receipt.Status, eventType, AlreadyProcessed: false);
        }
    }

    private async Task<Outcome<WebhookHandleResultDto>> ResolveConflictAsync(BillingWebhookEvent attempted, CancellationToken ct)
    {
        var winner = await repository.FindWebhookEventAsync(attempted.Provider, attempted.ExternalEventId, ct);
        if (winner is { Status: BillingWebhookEvent.Processed } && winner.PayloadHash == attempted.PayloadHash)
        {
            return Duplicate(winner.EventType);
        }

        // Do not report a competing, uncommitted operation as a successful delivery.
        return (DomainFailure)new ConflictFailure(BillingErrorCodes.WebhookConflict, "Billing state changed. Retry this event.");
    }

    private static WebhookHandleResultDto Duplicate(string eventType) =>
        new("DuplicateIgnored", eventType, AlreadyProcessed: true);
}
