using System.Text.Json.Serialization;

namespace LangLab.Billing.Application;

public static class CheckoutHeaders
{
    public const string IdempotencyKey = "Idempotency-Key";
}

public sealed record TeamSalesContact(string Email);

public sealed record BillingStatusDto(
    string Provider,
    bool PaymentsEnabled,
    bool EmbeddedCheckoutEnabled,
    string TeamContactEmail);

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
    string? CancelUrl = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Embedded = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool DarkMode = false);

public sealed record EmbeddedCheckoutDto(string PublishableKey, string ClientSecret)
{
    public override string ToString() => nameof(EmbeddedCheckoutDto);
}

public sealed record CheckoutSessionResponseDto(
    string Provider,
    string SessionId,
    string? CheckoutUrl,
    VatBreakdownDto VatBreakdown,
    EmbeddedCheckoutDto? EmbeddedCheckout = null);
