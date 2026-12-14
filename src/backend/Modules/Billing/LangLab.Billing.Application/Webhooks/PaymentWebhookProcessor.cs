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
            case "checkout.session.completed":
                await CheckoutAsync(receipt, data, ct);
                break;
            case "charge.refunded":
                await RefundAsync(receipt, data, ct);
                break;
            case "invoice.paid":
            case "invoice.payment_failed":
            case "customer.subscription.updated":
            case "customer.subscription.deleted":
                await UpdateSubscriptionAsync(receipt, data, ct);
                break;
            default:
                receipt.MarkProcessed(now);
                break;
        }
    }

    private async Task CheckoutAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var sessionId = data.Text("id");
        var externalId = data.Reference("subscription");
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(externalId)
            || externalId.Length > 128 || externalId != externalId.Trim()) return;

        var sub = await repository.FindSubscriptionByCheckoutSessionIdAsync(receipt.Provider, sessionId, ct);
        if (sub is null) return;

        if (sub.Status == SubscriptionStatus.Active && sub.ExternalSubscriptionId == externalId)
        {
            receipt.MarkProcessed(now);
            return;
        }

        if (sub.Status != SubscriptionStatus.Incomplete ||
            await repository.FindSubscriptionByExternalIdAsync(receipt.Provider, externalId, ct) is not null) return;

        var paymentRef = data.Reference("payment_intent") ?? data.Reference("invoice") ?? receipt.ExternalEventId;
        var details = data.Child("customer_details");
        await settlement.StageActivationAsync(sub, paymentRef, ct,
            externalSubscriptionId: externalId,
            externalCustomerId: data.Reference("customer"),
            customerCountryCode: details.Child("address").Text("country"),
            customerVatNumber: details.Child("tax_ids").FirstItem().Text("value"),
            customerName: details.Text("name"),
            customerEmail: details.Text("email"));
        receipt.AwaitPlanSync(sub.Id);
    }

    private async Task RefundAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        if (data.Amount("amount_refunded") is not int refunded || refunded <= 0) return;

        var references = new[] { data.Reference("payment_intent"), data.Reference("invoice"), data.Text("id") }
            .OfType<string>().Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        Invoice? invoice = null;
        if (references.Length > 0)
        {
            invoice = await repository.FindOriginalInvoiceAsync(references, ct);
        }
        else if (isDevMode && Guid.TryParse(data.Text("invoiceId"), out var internalId))
        {
            invoice = await repository.FindInvoiceByIdAsync(internalId, ct);
        }

        if (invoice?.SubscriptionId is not { } subscriptionId
            || invoice.Kind != InvoiceKind.Invoice || refunded > invoice.TotalCents
            || !string.Equals(invoice.Currency, data.Text("currency"), StringComparison.OrdinalIgnoreCase)
            || data.Child("amount").ValueKind != JsonValueKind.Undefined && data.Amount("amount") != invoice.TotalCents
            || refunded < invoice.TotalCents && (data.Amount("amount") != invoice.TotalCents ||
                data.Child("refunded").ValueKind != JsonValueKind.False)
            || refunded == invoice.TotalCents && data.Child("refunded").ValueKind is not (JsonValueKind.Undefined or JsonValueKind.True)
            || data.Text("invoiceId") is { } id && (!Guid.TryParse(id, out var parsed) || parsed != invoice.Id)) return;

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

        var status = data.Text("status");
        var deleted = receipt.EventType == "customer.subscription.deleted"
            || receipt.EventType == "customer.subscription.updated" && status == "canceled";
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
        else if (receipt.EventType == "invoice.paid")
        {
            var period = data.Child("lines").Child("data").FirstItem().Child("period");
            var end = period.Timestamp("end");
            if (end is null && period.Child("end").ValueKind != JsonValueKind.Undefined) return;
            if (sub.Status == SubscriptionStatus.Active && (end is null || end == sub.CurrentPeriodEndUtc))
            {
                receipt.MarkProcessed(now);
            }
            else if (end is { } confirmedEnd && sub.TryRecordPayment(confirmedEnd, now))
            {
                receipt.AwaitPlanSync(sub.Id);
            }
        }
        else if (receipt.EventType == "invoice.payment_failed" || status is "past_due" or "unpaid")
        {
            sub.MarkPastDue(now.AddDays(5), now);
            receipt.MarkProcessed(now);
        }
        else if (data.Child("cancel_at_period_end").ValueKind == JsonValueKind.True)
        {
            sub.ScheduleCancelAtPeriodEnd(now);
            receipt.MarkProcessed(now);
        }
        else if (status == "active")
        {
            var start = data.Timestamp("current_period_start") ?? sub.CurrentPeriodStartUtc;
            var end = data.Timestamp("current_period_end") ?? sub.CurrentPeriodEndUtc;
            if (end < sub.CurrentPeriodEndUtc || end <= start || end <= now) return;
            sub.Activate(sub.ExternalSubscriptionId, start, end, now);
            receipt.AwaitPlanSync(sub.Id);
        }
    }

    private async Task<Subscription?> ResolveSubscriptionAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var direct = data.Reference("subscription");
        var linked = receipt.EventType.StartsWith("invoice.", StringComparison.Ordinal)
            ? data.Child("parent").Child("subscription_details").Reference("subscription")
            : data.Text("id");
        if (direct is not null && linked is not null && direct != linked) return null;

        var externalId = linked ?? direct;
        var internalId = data.Text("subscriptionId");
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
        if (data.Child("customer").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return true;
        var customer = await repository.FindCustomerByUserIdAsync(sub.UserId, ct);
        return customer is not null && customer.Provider == sub.Provider
            && customer.ExternalCustomerId == data.Reference("customer");
    }
}
