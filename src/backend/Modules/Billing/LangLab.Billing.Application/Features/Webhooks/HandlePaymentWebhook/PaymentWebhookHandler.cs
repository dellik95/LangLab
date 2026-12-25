using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;

public sealed class PaymentWebhookHandler(
    IPaymentStore repository,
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
            return (DomainFailure)ValidationFailure.ForField(WebhookFields.Payload, "Malformed webhook JSON.");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var eventId = root.Text(WebhookFields.Id);
            var eventType = root.Text(WebhookFields.Type);
            if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > BillingLimits.ExternalIdMaxLength || eventId != eventId.Trim()
                || string.IsNullOrWhiteSpace(eventType) || eventType.Length > BillingLimits.WebhookEventTypeMaxLength || eventType != eventType.Trim())
            {
                return (DomainFailure)ValidationFailure.ForField(WebhookFields.Payload, "Webhook must include valid 'id' and 'type'.");
            }

            var data = root.Child(WebhookFields.Data).Child(WebhookFields.Object);
            provider = paymentGateway.ProviderName;
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawPayload)));
            var receipt = await repository.FindWebhookEventAsync(provider, eventId, cancellationToken);
            if (receipt is null)
            {
                receipt = BillingWebhookEvent.Create(provider, eventId, eventType, hash, clock.UtcNow, WebhookFingerprint.ForObject(data));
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
                var processor = new PaymentWebhookProcessor(repository, settlement, clock.UtcNow);
                await processor.ApplyAsync(receipt, data, cancellationToken);
                if (data.ValueKind != JsonValueKind.Object) receipt.FlagForReview();

                // Use the receipt ID as the durable message ID, including on redelivery.
                if (!await settlement.CommitAsync(receipt.PendingPlanSubscriptionId, receipt.Id, cancellationToken))
                {
                    return await ResolveConflictAsync(receipt, cancellationToken);
                }
            }

            if (receipt.Status == BillingWebhookEvent.PendingPlanSync
                && await settlement.DeliverAsync(receipt.Id, cancellationToken))
                return new WebhookHandleResultDto(BillingWebhookEvent.Processed, eventType, AlreadyProcessed: false);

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
