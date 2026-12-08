using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using LangLab.Billing.Application.Payments;

namespace LangLab.Billing.Application.Webhooks;

public sealed class PaymentWebhookHandler(IBillingRepository repository, IPaymentGateway paymentGateway, IClock clock, IUserBillingPlanSync planSync, PaymentSettlement settlement)
{
    public async Task<Outcome<WebhookHandleResultDto>> HandleWebhookAsync(
        string provider,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.VerifyWebhookSignature(rawPayload, signatureHeader))
        {
            return (DomainFailure)new UnauthorizedFailure(BillingErrorCodes.InvalidWebhookSignature, "Invalid webhook signature.");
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
            var eventId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
            var eventType = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
            {
                return (DomainFailure)ValidationFailure.ForField("payload", "Webhook must include 'id' and 'type'.");
            }

            if (await repository.WebhookEventExistsAsync(provider, eventId, cancellationToken))
            {
                return new WebhookHandleResultDto("DuplicateIgnored", eventType, AlreadyProcessed: true);
            }

            var dataObj = root.TryGetProperty("data", out var dEl) && dEl.TryGetProperty("object", out var oEl)
                ? oEl
                : root;

            var nowUtc = clock.UtcNow;
            switch (eventType)
            {
                case "checkout.session.completed":
                {
                    var sessionId = dataObj.TryGetProperty("id", out var sidEl) ? sidEl.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(sessionId))
                    {
                        var sub = await repository.FindSubscriptionByCheckoutSessionIdAsync(sessionId, cancellationToken);
                        if (sub is not null && sub.Status != SubscriptionStatus.Active)
                        {
                            await settlement.ActivateSubscriptionAndIssueInvoiceAsync(sub, eventId, cancellationToken);
                        }
                    }
                    break;
                }
                case "invoice.payment_failed":
                {
                    if (dataObj.TryGetProperty("subscriptionId", out var subIdEl) && Guid.TryParse(subIdEl.GetString(), out var subId))
                    {
                        var sub = await repository.FindSubscriptionByIdAsync(subId, cancellationToken);
                        sub?.MarkPastDue(nowUtc.AddDays(5), nowUtc);
                    }
                    break;
                }
                case "customer.subscription.deleted":
                {
                    if (dataObj.TryGetProperty("subscriptionId", out var subIdEl) && Guid.TryParse(subIdEl.GetString(), out var subId))
                    {
                        var sub = await repository.FindSubscriptionByIdAsync(subId, cancellationToken);
                        if (sub is not null)
                        {
                            sub.CancelImmediately(nowUtc);
                            await planSync.SyncUserPlanAsync(sub.UserId, PlanCodes.Free, cancellationToken);
                        }
                    }
                    break;
                }
                case "charge.refunded":
                {
                    if (dataObj.TryGetProperty("invoiceId", out var invIdEl) && Guid.TryParse(invIdEl.GetString(), out var invId))
                    {
                        await settlement.IssueRefundAsync(invId, cancellationToken);
                    }
                    break;
                }
            }

            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawPayload))).ToLowerInvariant();
            await repository.AddWebhookEventAsync(
                BillingWebhookEvent.Create(provider, eventId, eventType, payloadHash, "Processed", nowUtc),
                cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);

            return new WebhookHandleResultDto("Processed", eventType, AlreadyProcessed: false);
        }
    }
}
