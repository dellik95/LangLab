using LangLab.Billing.Contracts;
namespace LangLab.Billing.Application;

public sealed record BillingPlanDto(
    Guid Id,
    string Code,
    string Name,
    string Currency,
    int MonthlyPriceCents,
    int AnnualPriceCents,
    IReadOnlyList<string> Features,
    int DisplayOrder,
    int MonthlyTokensPerAgent,
    int MonthlyTranslationCharacters,
    bool RequiresQuote)
{
    public IReadOnlyDictionary<string, bool> Entitlements =>
        LangLab.Billing.Contracts.PlanEntitlementMatrix.ResolveEntitlements(Code);
}

public sealed record AdminBillingOverviewDto(
    IReadOnlyList<BillingPlanDto> Plans,
    IReadOnlyList<SubscriptionDto> RecentSubscriptions,
    IReadOnlyList<InvoiceDto> RecentInvoices,
    int TotalActiveSubscriptions,
    long TotalPaidRevenueCents,
    string PaymentProvider);
