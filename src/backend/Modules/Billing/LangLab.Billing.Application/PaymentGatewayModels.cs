using LangLab.Billing.Domain.Enums;

namespace LangLab.Billing.Application;

public sealed record PaymentGatewayCheckoutRequest(
    Guid IntentId,
    Guid UserId,
    string UserEmail,
    string CustomerName,
    string PlanCode,
    string PlanName,
    BillingCycle BillingCycle,
    int TotalAmountCents,
    string Currency,
    string CountryCode,
    string SuccessUrl,
    string CancelUrl,
    string? StripePriceId,
    string? ExistingExternalCustomerId = null,
    bool Embedded = false,
    bool DarkMode = false);

public enum CheckoutSessionState { Open, Complete, Expired }

public sealed record PaymentGatewayCheckoutResult(
    string Provider,
    string SessionId,
    string? CheckoutUrl,
    DateTimeOffset? ExpiresAtUtc = null,
    EmbeddedCheckoutDto? EmbeddedCheckout = null,
    CheckoutSessionState State = CheckoutSessionState.Open);
