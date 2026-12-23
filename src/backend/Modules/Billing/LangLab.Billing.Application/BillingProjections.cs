using LangLab.Billing.Contracts;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

internal static class BillingProjections
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static BillingPlanDto MapPlan(BillingPlan p, PlanTokenLimits limits, TranslationLimits translations)
    {
        string[] features;
        try
        {
            features = JsonSerializer.Deserialize<string[]>(p.FeaturesJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            features = [];
        }

        return new BillingPlanDto(p.Id, p.Code, p.Name, p.Currency, p.MonthlyPriceCents, p.AnnualPriceCents, features, p.DisplayOrder,
            limits.MonthlyTokensPerAgent(p.Code), translations.ForPlan(p.Code), p.RequiresQuote);
    }

    internal static SubscriptionDto MapSubscription(Subscription s) => new(
        s.Id, PlanCodes.Normalize(s.PlanCode), s.BillingCycle.ToString(), s.Status.ToString(), s.Provider,
        s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc, s.GracePeriodEndUtc, s.CancelAtPeriodEnd, s.CanceledAtUtc,
        CancellationPending: s.CancellationRequestId.HasValue && s.Status != Domain.Enums.SubscriptionStatus.Canceled);

    internal static InvoiceDto MapInvoice(Invoice i) => new(
        i.Id, i.InvoiceNumber, i.Kind.ToString(), i.RelatedInvoiceId, i.PlanCode, i.Currency,
        i.SubtotalCents, i.VatRatePercent, i.VatAmountCents, i.TotalCents,
        i.CountryCode, i.CustomerName, i.Status.ToString(), i.IssuedAtUtc);
}
