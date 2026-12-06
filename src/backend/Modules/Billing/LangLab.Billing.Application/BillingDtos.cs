namespace LangLab.Billing.Application;

public sealed record BillingStatusDto(
    string Provider,
    bool PaymentsEnabled,
    bool IsDevMode);

public sealed record BillingPlanDto(
    Guid Id,
    string Code,
    string Name,
    string Currency,
    int MonthlyPriceCents,
    int AnnualPriceCents,
    IReadOnlyList<string> Features,
    int DisplayOrder);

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
    string CountryCode,
    string? VatNumber,
    bool WithdrawalWaiverAccepted,
    string? SuccessUrl = null,
    string? CancelUrl = null);

public sealed record CheckoutSessionResponseDto(
    string Provider,
    string SessionId,
    string CheckoutUrl,
    bool IsDevMode,
    VatBreakdownDto VatBreakdown);

public sealed record CompleteDevCheckoutRequest(string SessionId);

public sealed record SubscriptionDto(
    Guid Id,
    string PlanCode,
    string BillingCycle,
    string Status,
    string Provider,
    DateTimeOffset CurrentPeriodStartUtc,
    DateTimeOffset CurrentPeriodEndUtc,
    DateTimeOffset? GracePeriodEndUtc,
    bool CancelAtPeriodEnd,
    DateTimeOffset? CanceledAtUtc);

public sealed record InvoiceDto(
    Guid Id,
    string InvoiceNumber,
    string Kind,
    Guid? RelatedInvoiceId,
    string PlanCode,
    string Currency,
    int SubtotalCents,
    decimal VatRatePercent,
    int VatAmountCents,
    int TotalCents,
    string CountryCode,
    string CustomerName,
    string Status,
    DateTimeOffset IssuedAtUtc);

public sealed record PortalSessionDto(string Url, string Provider);

public sealed record WebhookHandleResultDto(string Status, string EventType, bool AlreadyProcessed);

public sealed record AdminRefundRequest(string? Reason);

public sealed record AdminBillingOverviewDto(
    IReadOnlyList<BillingPlanDto> Plans,
    IReadOnlyList<SubscriptionDto> RecentSubscriptions,
    IReadOnlyList<InvoiceDto> RecentInvoices,
    int TotalActiveSubscriptions,
    long TotalPaidRevenueCents,
    string PaymentProvider);
