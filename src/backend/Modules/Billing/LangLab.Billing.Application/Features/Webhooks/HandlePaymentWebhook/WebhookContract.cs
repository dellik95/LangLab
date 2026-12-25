namespace LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;

internal static class WebhookEventTypes
{
    internal const string InvoicePaid = "invoice.paid";
    internal const string InvoicePaymentFailed = "invoice.payment_failed";
    internal const string CheckoutSessionCompleted = "checkout.session.completed";
    internal const string CheckoutPaymentSucceeded = "checkout.session.async_payment_succeeded";
    internal const string ChargeRefunded = "charge.refunded";
    internal const string CustomerSubscriptionUpdated = "customer.subscription.updated";
    internal const string CustomerSubscriptionDeleted = "customer.subscription.deleted";
}

internal static class InvoiceBillingReasons
{
    internal const string SubscriptionCreate = "subscription_create";
}

internal static class CheckoutPaymentStates
{
    internal const string Paid = "paid";
    internal const string Unpaid = "unpaid";
    internal const string NoPaymentRequired = "no_payment_required";
}

public static class ProviderSubscriptionStates
{
    public const string Active = "active";
    public const string Canceled = "canceled";
    public const string Unpaid = "unpaid";
    public const string PastDue = "past_due";
}

public static class WebhookFields
{
    public const string Id = "id";
    internal const string Data = "data";
    internal const string Object = "object";
    internal const string Type = "type";
    public const string PlanCode = "planCode";
    public const string UserId = "userId";
    public const string Metadata = "metadata";
    public const string CheckoutIntentId = "checkoutIntentId";
    public const string ClientReferenceId = "client_reference_id";
    public const string ExpiresAt = "expires_at";
    internal const string PaymentStatus = "payment_status";
    internal const string AmountTotal = "amount_total";
    internal const string BillingReason = "billing_reason";
    internal const string AmountPaid = "amount_paid";
    internal const string PaymentIntent = "payment_intent";
    internal const string Amount = "amount";
    internal const string AmountRefunded = "amount_refunded";
    internal const string Refunded = "refunded";
    internal const string Invoice = "invoice";
    internal const string Currency = "currency";
    internal const string Subscription = "subscription";
    public const string Customer = "customer";
    internal const string CustomerDetails = "customer_details";
    internal const string Country = "country";
    internal const string Address = "address";
    internal const string TaxIds = "tax_ids";
    internal const string Value = "value";
    internal const string Name = "name";
    internal const string Email = "email";
    public const string Status = "status";
    internal const string CurrentPeriodStart = "current_period_start";
    internal const string CurrentPeriodEnd = "current_period_end";
    internal const string CancelAtPeriodEnd = "cancel_at_period_end";
    internal const string Lines = "lines";
    internal const string HasMore = "has_more";
    internal const string Period = "period";
    internal const string Start = "start";
    internal const string End = "end";
    internal const string Parent = "parent";
    internal const string SubscriptionDetails = "subscription_details";
    internal const string InvoiceId = "invoiceId";
    internal const string SubscriptionId = "subscriptionId";
    internal const string Payload = "payload";
}
