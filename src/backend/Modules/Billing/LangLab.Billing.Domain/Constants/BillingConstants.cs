namespace LangLab.Billing.Domain.Constants;

public static class BillingSchema
{
    public const string Name = "billing";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
    public const int FirstInvoiceNumber = 1;
    public const int InvoiceNumberIncrement = 1;
    public const string InvoiceNumberSequence = "InvoiceNumberSeq";
}

public static class BillingProviders
{
    public const string Unconfigured = "stripe_unconfigured";
    public const string Stripe = "stripe";
}

public static class BillingLimits
{
    public const int IdempotencyKeyMaxLength = 255;
    public const int ExternalIdMaxLength = 128;
    public const int WebhookEventTypeMaxLength = 100;
    public const int MaxCancellationAttempts = 8;
    public static readonly TimeSpan PaymentGracePeriod = TimeSpan.FromDays(5);
}

public static class BillingErrorCodes
{
    public const string InvalidCheckoutKey = "billing.invalid_checkout_key";
    public const string CheckoutKeyConflict = "billing.checkout_key_conflict";
    public const string CheckoutInProgress = "billing.checkout_in_progress";
    public const string CheckoutConfirmed = "billing.checkout_confirmed";
    public const string CheckoutExpired = "billing.checkout_expired";
    public const string PaymentsDisabled = "BILLING_PAYMENTS_DISABLED";
    public const string CustomerNotLinked = "billing.customer_not_linked";
    public const string SubscriptionNotResumable = "SUBSCRIPTION_NOT_RESUMABLE";
    public const string ProviderConfirmationRequired = "billing.provider_confirmation_required";
    public const string PortalRequired = "billing.portal_required";
    public const string PlanNotFound = "billing.plan_not_found";
    public const string QuoteRequired = "billing.quote_required";
    public const string PlanNotBillable = "billing.plan_not_billable";
    public const string WithdrawalConsentRequired = "billing.withdrawal_consent_required";
    public const string SubscriptionNotFound = "billing.subscription_not_found";
    public const string InvoiceNotFound = "billing.invoice_not_found";
    public const string InvoiceAlreadyRefunded = "billing.invoice_already_refunded";
    public const string InvalidWebhookSignature = "billing.invalid_webhook_signature";
    public const string WebhookConflict = "billing.webhook_conflict";
    public const string InvalidCheckoutSession = "billing.invalid_checkout_session";
    public const string GatewayError = "billing.gateway_error";
}
