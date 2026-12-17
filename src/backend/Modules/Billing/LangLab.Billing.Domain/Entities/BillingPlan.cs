using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingPlan : Entity<Guid>
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Currency { get; private set; } = "EUR";
    public int MonthlyPriceCents { get; private set; }
    public int AnnualPriceCents { get; private set; }
    public string? StripeMonthlyPriceId { get; private set; }
    public string? StripeAnnualPriceId { get; private set; }
    public string FeaturesJson { get; private set; } = "[]";
    public bool RequiresQuote => Code == PlanCodes.Team;
    public bool IsActive { get; private set; } = true;
    public int DisplayOrder { get; private set; }

    private BillingPlan() { }

    public static BillingPlan Create(
        Guid id,
        string code,
        string name,
        int monthlyPriceCents,
        int annualPriceCents,
        string featuresJson,
        int displayOrder,
        string? stripeMonthlyPriceId = null,
        string? stripeAnnualPriceId = null) => new()
    {
        Id = id == Guid.Empty ? Guid.CreateVersion7() : id,
        Code = code.Trim().ToLowerInvariant(),
        Name = name.Trim(),
        Currency = "EUR",
        MonthlyPriceCents = Math.Max(0, monthlyPriceCents),
        AnnualPriceCents = Math.Max(0, annualPriceCents),
        StripeMonthlyPriceId = stripeMonthlyPriceId,
        StripeAnnualPriceId = stripeAnnualPriceId,
        FeaturesJson = string.IsNullOrWhiteSpace(featuresJson) ? "[]" : featuresJson,
        IsActive = true,
        DisplayOrder = displayOrder
    };

    public int GetAmountCents(BillingCycle cycle) =>
        cycle == BillingCycle.Annual ? AnnualPriceCents : MonthlyPriceCents;
}
