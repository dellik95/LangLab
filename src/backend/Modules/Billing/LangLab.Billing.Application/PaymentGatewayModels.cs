using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public sealed record PaymentGatewayCheckoutRequest(
    Guid UserId,
    string UserEmail,
    string CustomerName,
    string PlanCode,
    string PlanName,
    string BillingCycle,
    int TotalAmountCents,
    string Currency,
    string CountryCode,
    string SuccessUrl,
    string CancelUrl,
    string? StripePriceId);
public sealed record PaymentGatewayCheckoutResult(
    string Provider,
    string SessionId,
    string CheckoutUrl,
    bool IsDevMode);
