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

public sealed class PaymentWebhookHandler(
    IBillingRepository repository,
    IPaymentGateway paymentGateway,
    IClock clock,
    IUserBillingPlanSync planSync,
    PaymentSettlement settlement)
{
    public async Task<Outcome<WebhookHandleResultDto>> HandleAsync(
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
            var eventId = TryGetString(root, "id");
            var eventType = TryGetString(root, "type");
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
                    var sessionId = TryGetString(dataObj, "id");
                    var externalSubId = TryGetString(dataObj, "subscription");
                    var externalCustId = TryGetString(dataObj, "customer");
                    var paymentRef = TryGetString(dataObj, "payment_intent") ?? TryGetString(dataObj, "invoice") ?? eventId;
                    var (customerCountry, customerVat, customerName, customerEmail) = TryExtractCustomerDetails(dataObj);

                    if (!string.IsNullOrWhiteSpace(sessionId))
                    {
                        var sub = await repository.FindSubscriptionByCheckoutSessionIdAsync(sessionId, cancellationToken);
                        if (sub is not null && sub.Status != SubscriptionStatus.Active)
                        {
                            await settlement.ActivateSubscriptionAndIssueInvoiceAsync(
                                sub,
                                paymentRef,
                                cancellationToken,
                                externalSubscriptionId: externalSubId,
                                externalCustomerId: externalCustId,
                                customerCountryCode: customerCountry,
                                customerVatNumber: customerVat,
                                customerName: customerName,
                                customerEmail: customerEmail);
                        }
                    }
                    break;
                }
                case "invoice.paid":
                {
                    var sub = await ResolveSubscriptionAsync(dataObj, cancellationToken);
                    if (sub is not null)
                    {
                        var periodEnd = TryExtractInvoicePeriodEnd(dataObj)
                            ?? (sub.BillingCycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1));
                        var externalSubId = TryGetString(dataObj, "subscription") ?? sub.ExternalSubscriptionId;
                        sub.Activate(externalSubId, nowUtc, periodEnd, nowUtc);
                        await planSync.SyncUserPlanAsync(sub.UserId, sub.PlanCode, cancellationToken);
                    }
                    break;
                }
                case "invoice.payment_failed":
                {
                    var sub = await ResolveSubscriptionAsync(dataObj, cancellationToken);
                    sub?.MarkPastDue(nowUtc.AddDays(5), nowUtc);
                    break;
                }
                case "customer.subscription.updated":
                {
                    var sub = await ResolveSubscriptionAsync(dataObj, cancellationToken);
                    if (sub is not null)
                    {
                        var status = TryGetString(dataObj, "status")?.ToLowerInvariant();
                        var cancelAtPeriodEnd = dataObj.TryGetProperty("cancel_at_period_end", out var capEl)
                            && capEl.ValueKind == JsonValueKind.True;

                        if (status == "past_due" || status == "unpaid")
                        {
                            sub.MarkPastDue(nowUtc.AddDays(5), nowUtc);
                        }
                        else if (status == "canceled")
                        {
                            sub.CancelImmediately(nowUtc);
                            await planSync.SyncUserPlanAsync(sub.UserId, PlanCodes.Free, cancellationToken);
                        }
                        else if (cancelAtPeriodEnd)
                        {
                            sub.ScheduleCancelAtPeriodEnd(nowUtc);
                        }
                        else if (status == "active")
                        {
                            var periodStart = TryGetUnixTimestamp(dataObj, "current_period_start") ?? sub.CurrentPeriodStartUtc;
                            var periodEnd = TryGetUnixTimestamp(dataObj, "current_period_end") ?? sub.CurrentPeriodEndUtc;
                            sub.Activate(TryGetString(dataObj, "id") ?? sub.ExternalSubscriptionId, periodStart, periodEnd, nowUtc);
                            await planSync.SyncUserPlanAsync(sub.UserId, sub.PlanCode, cancellationToken);
                        }
                    }
                    break;
                }
                case "customer.subscription.deleted":
                {
                    var sub = await ResolveSubscriptionAsync(dataObj, cancellationToken);
                    if (sub is not null)
                    {
                        sub.CancelImmediately(nowUtc);
                        await planSync.SyncUserPlanAsync(sub.UserId, PlanCodes.Free, cancellationToken);
                    }
                    break;
                }
                case "charge.refunded":
                {
                    var invoiceId = await ResolveInvoiceIdForRefundAsync(dataObj, cancellationToken);
                    if (invoiceId.HasValue)
                    {
                        await settlement.IssueRefundAsync(invoiceId.Value, cancellationToken);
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

    private async Task<Subscription?> ResolveSubscriptionAsync(JsonElement dataObj, CancellationToken ct)
    {
        // 1. Internal Guid subscriptionId (backwards-compatible with internal/test payloads)
        if (Guid.TryParse(TryGetString(dataObj, "subscriptionId"), out var internalSubId))
        {
            var byId = await repository.FindSubscriptionByIdAsync(internalSubId, ct);
            if (byId is not null) return byId;
        }

        // 2. Real Stripe Subscription ID: `subscription` (on invoice events) or `id` (on customer.subscription.* events)
        var stripeSubId = TryGetString(dataObj, "subscription");
        if (string.IsNullOrWhiteSpace(stripeSubId))
        {
            var objId = TryGetString(dataObj, "id");
            if (!string.IsNullOrWhiteSpace(objId) && objId.StartsWith("sub_", StringComparison.Ordinal))
            {
                stripeSubId = objId;
            }
        }

        if (!string.IsNullOrWhiteSpace(stripeSubId))
        {
            var byExternal = await repository.FindSubscriptionByExternalIdAsync(stripeSubId, ct);
            if (byExternal is not null) return byExternal;
        }

        // 3. Real Stripe Customer ID (`cus_...`) -> UserId -> Latest Subscription
        var stripeCustId = TryGetString(dataObj, "customer");
        if (!string.IsNullOrWhiteSpace(stripeCustId))
        {
            var customer = await repository.FindCustomerByExternalIdAsync(stripeCustId, ct);
            if (customer is not null)
            {
                return await repository.FindLatestSubscriptionForUserAsync(customer.UserId, ct);
            }
        }

        // 4. Stripe metadata.userId fallback
        if (dataObj.TryGetProperty("metadata", out var meta)
            && Guid.TryParse(TryGetString(meta, "userId"), out var metaUserId))
        {
            return await repository.FindLatestSubscriptionForUserAsync(metaUserId, ct);
        }

        return null;
    }

    private async Task<Guid?> ResolveInvoiceIdForRefundAsync(JsonElement dataObj, CancellationToken ct)
    {
        if (Guid.TryParse(TryGetString(dataObj, "invoiceId"), out var internalInvId))
        {
            return internalInvId;
        }

        foreach (var key in new[] { "payment_intent", "invoice", "id" })
        {
            var refVal = TryGetString(dataObj, key);
            if (!string.IsNullOrWhiteSpace(refVal))
            {
                var inv = await repository.FindInvoiceByExternalPaymentIdAsync(refVal, ct);
                if (inv is not null) return inv.Id;
            }
        }

        var stripeCustId = TryGetString(dataObj, "customer");
        if (!string.IsNullOrWhiteSpace(stripeCustId))
        {
            var customer = await repository.FindCustomerByExternalIdAsync(stripeCustId, ct);
            if (customer is not null)
            {
                var invoices = await repository.GetInvoicesForUserAsync(customer.UserId, ct);
                return invoices.FirstOrDefault(i => i.Kind == InvoiceKind.Invoice && i.Status == InvoiceStatus.Paid)?.Id;
            }
        }

        return null;
    }

    private static (string? Country, string? VatNumber, string? Name, string? Email) TryExtractCustomerDetails(JsonElement sessionObj)
    {
        if (sessionObj.ValueKind != JsonValueKind.Object
            || !sessionObj.TryGetProperty("customer_details", out var details)
            || details.ValueKind != JsonValueKind.Object)
        {
            return (null, null, null, null);
        }

        string? country = null;
        if (details.TryGetProperty("address", out var address) && address.ValueKind == JsonValueKind.Object)
        {
            country = TryGetString(address, "country");
        }

        string? vatNumber = null;
        if (details.TryGetProperty("tax_ids", out var taxIds)
            && taxIds.ValueKind == JsonValueKind.Array
            && taxIds.GetArrayLength() > 0)
        {
            vatNumber = TryGetString(taxIds[0], "value");
        }

        var name = TryGetString(details, "name");
        var email = TryGetString(details, "email");
        return (country, vatNumber, name, email);
    }

    private static DateTimeOffset? TryExtractInvoicePeriodEnd(JsonElement invoiceObj)
    {
        if (invoiceObj.TryGetProperty("lines", out var lines)
            && lines.TryGetProperty("data", out var data)
            && data.ValueKind == JsonValueKind.Array
            && data.GetArrayLength() > 0)
        {
            var first = data[0];
            if (first.TryGetProperty("period", out var period))
            {
                return TryGetUnixTimestamp(period, "end");
            }
        }

        return null;
    }

    private static DateTimeOffset? TryGetUnixTimestamp(JsonElement obj, string property) =>
        obj.TryGetProperty(property, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var ts) && ts > 0
            ? DateTimeOffset.FromUnixTimeSeconds(ts)
            : null;

    private static string? TryGetString(JsonElement obj, string property) =>
        obj.ValueKind == JsonValueKind.Object
        && obj.TryGetProperty(property, out var el)
        && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;
}
