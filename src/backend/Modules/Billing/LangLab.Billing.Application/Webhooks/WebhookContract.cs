namespace LangLab.Billing.Application.Webhooks;

internal static class WebhookEventTypes
{
    internal const string InvoicePaid = "invoice.paid";
    internal const string InvoicePaymentFailed = "invoice.payment_failed";
    internal const string CheckoutSessionCompleted = "checkout.session.completed";
    internal const string ChargeRefunded = "charge.refunded";
    internal const string CustomerSubscriptionUpdated = "customer.subscription.updated";
    internal const string CustomerSubscriptionDeleted = "customer.subscription.deleted";
}

internal static class ProviderSubscriptionStates
{
    internal const string Active = "active";
    internal const string Canceled = "canceled";
    internal const string Unpaid = "unpaid";
    internal const string PastDue = "past_due";
}

internal static class WebhookFields
{
    internal const string Id = "id";
    internal const string Data = "data";
    internal const string Object = "object";
    internal const string Type = "type";
    internal const string PaymentIntent = "payment_intent";
    internal const string Amount = "amount";
    internal const string AmountRefunded = "amount_refunded";
    internal const string Refunded = "refunded";
    internal const string Invoice = "invoice";
    internal const string Currency = "currency";
    internal const string Subscription = "subscription";
    internal const string Customer = "customer";
    internal const string CustomerDetails = "customer_details";
    internal const string Country = "country";
    internal const string Address = "address";
    internal const string TaxIds = "tax_ids";
    internal const string Value = "value";
    internal const string Name = "name";
    internal const string Email = "email";
    internal const string Status = "status";
    internal const string CurrentPeriodStart = "current_period_start";
    internal const string CurrentPeriodEnd = "current_period_end";
    internal const string CancelAtPeriodEnd = "cancel_at_period_end";
    internal const string Lines = "lines";
    internal const string Period = "period";
    internal const string End = "end";
    internal const string Parent = "parent";
    internal const string SubscriptionDetails = "subscription_details";
    internal const string InvoiceId = "invoiceId";
    internal const string SubscriptionId = "subscriptionId";
    internal const string Payload = "payload";
}
