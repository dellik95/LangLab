namespace LangLab.Billing.Application;

public static class CheckoutHeaders
{
    public const string IdempotencyKey = "Idempotency-Key";
}

public sealed record BillingStatusDto(
    string Provider,
    bool PaymentsEnabled);

public sealed record VatBreakdownDto(
    string CountryCode,
    decimal VatRatePercent,
    int SubtotalCents,
    int VatAmountCents,
    int TotalCents,
    bool ReverseChargeApplied);

public sealed record CreateCheckoutRequest(
    string PlanCode,
    string BillingCycle,
    string? CountryCode = null,
    string? VatNumber = null,
    bool WithdrawalWaiverAccepted = true,
    string? SuccessUrl = null,
    string? CancelUrl = null);

public sealed record CheckoutSessionResponseDto(
    string Provider,
    string SessionId,
    string CheckoutUrl,
    VatBreakdownDto VatBreakdown);
