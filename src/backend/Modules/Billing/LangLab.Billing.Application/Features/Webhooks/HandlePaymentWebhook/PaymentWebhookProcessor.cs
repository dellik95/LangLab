using LangLab.Billing.Domain.Constants;
using System.Text.Json;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;

namespace LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;

// Stage only local changes. An unresolved event stays pending, so receiving the same
// signed body after the missing link is established can safely re-evaluate it.
internal sealed class PaymentWebhookProcessor(
    IPaymentStore repository,
    PaymentSettlement settlement,
    DateTimeOffset now)
{
    internal async Task ApplyAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        switch (receipt.EventType)
        {
            case WebhookEventTypes.CheckoutSessionCompleted:
            case WebhookEventTypes.CheckoutPaymentSucceeded:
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
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > BillingLimits.ExternalIdMaxLength || sessionId != sessionId.Trim()
            || string.IsNullOrWhiteSpace(externalId)
            || externalId.Length > BillingLimits.ExternalIdMaxLength || externalId != externalId.Trim()) return;

        var (sub, intent) = await ResolveCheckoutAsync(receipt.Provider, sessionId, data, ct);
        if (sub is null) return;

        if (sub.Status == SubscriptionStatus.Active && sub.ExternalSubscriptionId == externalId)
        {
            receipt.MarkProcessed(now);
            return;
        }

        if (sub.Status != SubscriptionStatus.Incomplete ||
            await repository.FindSubscriptionByExternalIdAsync(receipt.Provider, externalId, ct) is not null) return;

        // The signed session must match the price committed before the provider call,
        // even if the catalog or a configured Stripe price has changed since then.
        if (intent is not null && data.Amount(WebhookFields.AmountTotal) != intent.SubtotalCents + intent.VatAmountCents)
            return;

        var status = data.Text(WebhookFields.PaymentStatus);
        if (status == CheckoutPaymentStates.Unpaid && receipt.EventType == WebhookEventTypes.CheckoutSessionCompleted)
        {
            // A delayed payment will have a separate, signed success event.
            await BindSessionAsync(intent, sessionId, ct);
            receipt.MarkProcessed(now);
            return;
        }

        var paymentRef = data.Reference(WebhookFields.PaymentIntent) ?? data.Reference(WebhookFields.Invoice);
        if (string.IsNullOrWhiteSpace(paymentRef) || paymentRef.Length > BillingLimits.ExternalIdMaxLength
            || !string.Equals(data.Text(WebhookFields.Currency), Invoice.BillingCurrency, StringComparison.OrdinalIgnoreCase)
            || data.Amount(WebhookFields.AmountTotal) is not int totalCents || totalCents < 0
            || !(status == CheckoutPaymentStates.Paid || status == CheckoutPaymentStates.NoPaymentRequired && totalCents == 0))
            return;

        await BindSessionAsync(intent, sessionId, ct);
        var details = data.Child(WebhookFields.CustomerDetails);
        if (!await settlement.TryStageActivationAsync(sub, externalId, paymentRef, totalCents, ct,
            externalCustomerId: data.Reference(WebhookFields.Customer),
            customerCountryCode: details.Child(WebhookFields.Address).Text(WebhookFields.Country),
            customerVatNumber: details.Child(WebhookFields.TaxIds).FirstItem().Text(WebhookFields.Value),
            customerName: details.Text(WebhookFields.Name),
            customerEmail: details.Text(WebhookFields.Email))) return;
        receipt.AwaitPlanSync(sub.Id);
    }

    private async Task<(Subscription? Subscription, CheckoutIntent? Intent)> ResolveCheckoutAsync(string provider, string sessionId, JsonElement data, CancellationToken ct)
    {
        var metadata = data.Child(WebhookFields.Metadata);
        var rawIntent = metadata.Child(WebhookFields.CheckoutIntentId);
        if (rawIntent.ValueKind == JsonValueKind.Undefined)
        {
            var bound = await repository.FindSubscriptionByCheckoutSessionIdAsync(provider, sessionId, ct);
            if (bound is null) return default;
            return (bound, await repository.FindCheckoutByIdAsync(bound.Id, ct));
        }

        // Only a signed session carrying all of our references can finish an interrupted POST.
        if (!Guid.TryParseExact(metadata.Text(WebhookFields.CheckoutIntentId), "N", out var intentId)
            || !Guid.TryParse(data.Text(WebhookFields.ClientReferenceId), out var userId)
            || !Guid.TryParse(metadata.Text(WebhookFields.UserId), out var owner) || owner != userId) return default;
        var intent = await repository.FindCheckoutByIdAsync(intentId, ct);
        if (intent is null || intent.UserId != userId || intent.Subscription.UserId != userId
            || intent.Subscription.Provider != provider || intent.Subscription.PlanCode != metadata.Text(WebhookFields.PlanCode))
            return default;

        var sub = intent.Subscription;
        if (sub.CheckoutSessionId is not null) return sub.CheckoutSessionId == sessionId ? (sub, intent) : default;
        if (sub.Status != SubscriptionStatus.Incomplete ||
            await repository.FindSubscriptionByCheckoutSessionIdAsync(provider, sessionId, ct) is not null) return default;
        var customer = await repository.FindCustomerByUserIdAsync(userId, ct);
        if (customer?.LinkedCustomerId(provider) is { } linked && linked != data.Reference(WebhookFields.Customer))
            return default;

        return (sub, intent);
    }

    private async Task BindSessionAsync(CheckoutIntent? intent, string sessionId, CancellationToken ct)
    {
        if (intent is not null && intent.Subscription.CheckoutSessionId is null && intent.AttachSession(sessionId) is { } consent)
            await repository.AddWithdrawalConsentAsync(consent, ct);
    }

    private async Task RefundAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        if (data.Amount(WebhookFields.AmountRefunded) is not int refunded || refunded <= 0) return;

        var references = new[] { data.Reference(WebhookFields.PaymentIntent), data.Reference(WebhookFields.Invoice), data.Text(WebhookFields.Id) }
            .OfType<string>().Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        if (references.Length == 0) return;
        var invoice = await repository.FindOriginalInvoiceAsync(references, ct);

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
            await InvoicePaidAsync(receipt, sub, data, ct);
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

    private async Task InvoicePaidAsync(BillingWebhookEvent receipt, Subscription sub, JsonElement data, CancellationToken ct)
    {
        var lines = data.Child(WebhookFields.Lines);
        var items = lines.Child(WebhookFields.Data);
        var period = items.FirstItem().Child(WebhookFields.Period);
        var end = period.Timestamp(WebhookFields.End);
        if (data.Text(WebhookFields.BillingReason) == InvoiceBillingReasons.SubscriptionCreate)
        {
            // Checkout has already granted access. Confirm the single billed period without another plan change.
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1
                || lines.Child(WebhookFields.HasMore).ValueKind == JsonValueKind.True
                || period.Timestamp(WebhookFields.Start) is not { } start || end is null
                || data.Text(WebhookFields.Id) is not { Length: > 0 } invoiceId) return;

            var invoice = await repository.FindOriginalInvoiceAsync([invoiceId], ct);
            if (invoice is not null && invoice.TotalCents == data.Amount(WebhookFields.AmountPaid)
                && string.Equals(invoice.Currency, data.Text(WebhookFields.Currency), StringComparison.OrdinalIgnoreCase)
                && sub.TryConfirmCheckoutPeriod(invoice, start, end.Value, now))
                receipt.MarkProcessed(now);
            return;
        }

        if (end is null && period.Child(WebhookFields.End).ValueKind != JsonValueKind.Undefined) return;
        if (sub.Status == SubscriptionStatus.Active && (end is null || end == sub.CurrentPeriodEndUtc))
            receipt.MarkProcessed(now);
        else if (end is { } confirmedEnd && sub.TryRecordPayment(confirmedEnd, now))
            receipt.AwaitPlanSync(sub.Id);
    }

    private async Task<Subscription?> ResolveSubscriptionAsync(BillingWebhookEvent receipt, JsonElement data, CancellationToken ct)
    {
        var direct = data.Reference(WebhookFields.Subscription);
        var linked = receipt.EventType is WebhookEventTypes.InvoicePaid or WebhookEventTypes.InvoicePaymentFailed
            ? data.Child(WebhookFields.Parent).Child(WebhookFields.SubscriptionDetails).Reference(WebhookFields.Subscription)
            : data.Text(WebhookFields.Id);
        if (direct is not null && linked is not null && direct != linked) return null;

        var externalId = linked ?? direct;
        if (string.IsNullOrWhiteSpace(externalId)) return null;
        var sub = await repository.FindSubscriptionByExternalIdAsync(receipt.Provider, externalId, ct);
        var internalId = data.Text(WebhookFields.SubscriptionId);
        if (internalId is not null && (!Guid.TryParse(internalId, out var parsed) || sub?.Id != parsed)) return null;
        return sub;
    }

    private async Task<bool> MatchesCustomerAsync(Subscription sub, JsonElement data, CancellationToken ct)
    {
        if (data.Child(WebhookFields.Customer).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return true;
        var customer = await repository.FindCustomerByUserIdAsync(sub.UserId, ct);
        return customer is not null && customer.Provider == sub.Provider
            && customer.ExternalCustomerId == data.Reference(WebhookFields.Customer);
    }
}
