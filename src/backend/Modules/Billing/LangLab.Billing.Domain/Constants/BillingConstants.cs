namespace LangLab.Billing.Domain.Constants;

public static class BillingSchema
{
    public const string Name = "billing";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
    public const int FirstInvoiceNumber = 1;
    public const int InvoiceNumberIncrement = 1;
    public const string InvoiceNumberSequence = "InvoiceNumberSeq";
}

public static class BillingErrorCodes
{
    public const string PlanNotFound = "billing.plan_not_found";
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
