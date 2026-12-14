using LangLab.Billing.Domain.Constants;
using System.Text.Json;
using LangLab.Billing.Application.Payments;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;

namespace LangLab.Billing.Application.Webhooks;

// Stage only local changes. An unresolved event stays pending, so receiving the same
// signed body after the missing link is established can safely re-evaluate it.
internal sealed class PaymentWebhookProcessor(
    IBillingRepository repository,
    PaymentSettlement settlement,
    DateTimeOffset now,
    bool isDevMode)
{
    internal async Task ApplyAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        switch (receipt.EventType)
        {
            case WebhookEventTypes.CheckoutSessionCompleted:
                await CheckoutAsync(receipt, data, ct);
                break;
            case WebhookEventTypes.ChargeRefunded:
                await RefundAsync(receipt, data, ct);
                break;
            case WebhookEventTypes.InvoicePaid:
            case WebhookEventTypes.InvoicePaymentFailed:
            case WebhookEventTypes.CustomerSubscriptionUpdated:
            case WebhookEventTypes.CustomerSubscriptionDeleted:
                await UpdateSubscriptionAsync(receipt, data, ct);
                break;
            default:
                receipt.MarkProcessed(now);
                break;
        }
    }

    private async Task CheckoutAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var sessionId = data.Text(WebhookFields.Id);
        var externalId = data.Reference(WebhookFields.Subscription);
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(externalId)
            || externalId.Length > BillingLimits.ExternalIdMaxLength || externalId != externalId.Trim()) return;

        var sub = await repository.FindSubscriptionByCheckoutSessionIdAsync(receipt.Provider, sessionId, ct);
        if (sub is null) return;

        if (sub.Status == SubscriptionStatus.Active && sub.ExternalSubscriptionId == externalId)
        {
            receipt.MarkProcessed(now);
            return;
        }

        if (sub.Status != SubscriptionStatus.Incomplete ||
            await repository.FindSubscriptionByExternalIdAsync(receipt.Provider, externalId, ct) is not null) return;

        var paymentRef = data.Reference(WebhookFields.PaymentIntent) ?? data.Reference(WebhookFields.Invoice) ?? receipt.ExternalEventId;
        var details = data.Child(WebhookFields.CustomerDetails);
        await settlement.StageActivationAsync(sub, paymentRef, ct,
            externalSubscriptionId: externalId,
            externalCustomerId: data.Reference(WebhookFields.Customer),
            customerCountryCode: details.Child(WebhookFields.Address).Text(WebhookFields.Country),
            customerVatNumber: details.Child(WebhookFields.TaxIds).FirstItem().Text(WebhookFields.Value),
            customerName: details.Text(WebhookFields.Name),
            customerEmail: details.Text(WebhookFields.Email));
        receipt.AwaitPlanSync(sub.Id);
    }

    private async Task RefundAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        if (data.Amount(WebhookFields.AmountRefunded) is not int refunded || refunded <= 0) return;

        var references = new[] { data.Reference(WebhookFields.PaymentIntent), data.Reference(WebhookFields.Invoice), data.Text(WebhookFields.Id) }
            .OfType<string>().Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        Invoice? invoice = null;
        if (references.Length > 0)
        {
            invoice = await repository.FindOriginalInvoiceAsync(references, ct);
        }
        else if (isDevMode && Guid.TryParse(data.Text(WebhookFields.InvoiceId), out var internalId))
        {
            invoice = await repository.FindInvoiceByIdAsync(internalId, ct);
        }

        if (invoice?.SubscriptionId is not { } subscriptionId
            || invoice.Kind != InvoiceKind.Invoice || refunded > invoice.TotalCents
            || !string.Equals(invoice.Currency, data.Text(WebhookFields.Currency), StringComparison.OrdinalIgnoreCase)
            || data.Child(WebhookFields.Amount).ValueKind != JsonValueKind.Undefined && data.Amount(WebhookFields.Amount) != invoice.TotalCents
            || refunded < invoice.TotalCents && (data.Amount(WebhookFields.Amount) != invoice.TotalCents ||
                data.Child(WebhookFields.Refunded).ValueKind != JsonValueKind.False)
            || refunded == invoice.TotalCents && data.Child(WebhookFields.Refunded).ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True)
            || data.Text(WebhookFields.InvoiceId) is { } id && (!Guid.TryParse(id, out var parsed) || parsed != invoice.Id)) return;

        var sub = await repository.FindSubscriptionByIdAsync(subscriptionId, ct);
        if (sub is null || sub.UserId != invoice.UserId || sub.Provider != receipt.Provider
            || !await MatchesCustomerAsync(sub, data, ct)) return;

        if (invoice.Status == InvoiceStatus.Refunded || refunded <= invoice.RefundedCents)
        {
            receipt.MarkProcessed(now);
            return;
        }

        if (invoice.Status != InvoiceStatus.Paid) return;
        await settlement.StageRefundAsync(invoice, sub, refunded, ct);
        if (refunded == invoice.TotalCents) receipt.AwaitPlanSync(sub.Id);
        else receipt.MarkProcessed(now);
    }

    private async Task UpdateSubscriptionAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var sub = await ResolveSubscriptionAsync(receipt, data, ct);
        if (sub is null || sub.Status == SubscriptionStatus.Incomplete || !await MatchesCustomerAsync(sub, data, ct)) return;

        var status = data.Text(WebhookFields.Status);
        var deleted = receipt.EventType == WebhookEventTypes.CustomerSubscriptionDeleted
            || receipt.EventType == WebhookEventTypes.CustomerSubscriptionUpdated && status == ProviderSubscriptionStates.Canceled;
        if (sub.Status is SubscriptionStatus.Canceled or SubscriptionStatus.Refunded)
        {
            // A delayed charge or update cannot serve as an explicit renewal.
            if (deleted) receipt.MarkProcessed(now);
            return;
        }

        if (deleted)
        {
            sub.CancelImmediately(now);
            receipt.AwaitPlanSync(sub.Id);
        }
        else if (receipt.EventType == WebhookEventTypes.InvoicePaid)
        {
            var period = data.Child(WebhookFields.Lines).Child(WebhookFields.Data).FirstItem().Child(WebhookFields.Period);
            var end = period.Timestamp(WebhookFields.End);
            if (end is null && period.Child(WebhookFields.End).ValueKind != JsonValueKind.Undefined) return;
            if (sub.Status == SubscriptionStatus.Active && (end is null || end == sub.CurrentPeriodEndUtc))
            {
                receipt.MarkProcessed(now);
            }
            else if (end is { } confirmedEnd && sub.TryRecordPayment(confirmedEnd, now))
            {
                receipt.AwaitPlanSync(sub.Id);
            }
        }
        else if (receipt.EventType == WebhookEventTypes.InvoicePaymentFailed || status is ProviderSubscriptionStates.PastDue or ProviderSubscriptionStates.Unpaid)
        {
            sub.MarkPastDue(now + BillingLimits.PaymentGracePeriod, now);
            receipt.MarkProcessed(now);
        }
        else if (data.Child(WebhookFields.CancelAtPeriodEnd).ValueKind == JsonValueKind.True)
        {
            sub.ScheduleCancelAtPeriodEnd(now);
            receipt.MarkProcessed(now);
        }
        else if (status == ProviderSubscriptionStates.Active)
        {
            var start = data.Timestamp(WebhookFields.CurrentPeriodStart) ?? sub.CurrentPeriodStartUtc;
            var end = data.Timestamp(WebhookFields.CurrentPeriodEnd) ?? sub.CurrentPeriodEndUtc;
            if (end < sub.CurrentPeriodEndUtc || end <= start || end <= now) return;
            sub.Activate(sub.ExternalSubscriptionId, start, end, now);
            receipt.AwaitPlanSync(sub.Id);
        }
    }

    private async Task<Subscription?> ResolveSubscriptionAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var direct = data.Reference(WebhookFields.Subscription);
        var linked = receipt.EventType is WebhookEventTypes.InvoicePaid or WebhookEventTypes.InvoicePaymentFailed
            ? data.Child(WebhookFields.Parent).Child(WebhookFields.SubscriptionDetails).Reference(WebhookFields.Subscription)
            : data.Text(WebhookFields.Id);
        if (direct is not null && linked is not null && direct != linked) return null;

        var externalId = linked ?? direct;
        var internalId = data.Text(WebhookFields.SubscriptionId);
        if (!string.IsNullOrWhiteSpace(externalId))
        {
            var sub = await repository.FindSubscriptionByExternalIdAsync(receipt.Provider, externalId, ct);
            if (internalId is not null && (!Guid.TryParse(internalId, out var parsed) || sub?.Id != parsed)) return null;
            return sub;
        }

        if (!isDevMode || !Guid.TryParse(internalId, out var id)) return null;
        var local = await repository.FindSubscriptionByIdAsync(id, ct);
        return local?.Provider == receipt.Provider ? local : null;
    }

    private async Task<bool> MatchesCustomerAsync(Subscription sub, JsonElement data, CancellationToken ct)
    {
        if (data.Child(WebhookFields.Customer).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return true;
        var customer = await repository.FindCustomerByUserIdAsync(sub.UserId, ct);
        return customer is not null && customer.Provider == sub.Provider
            && customer.ExternalCustomerId == data.Reference(WebhookFields.Customer);
    }
}
