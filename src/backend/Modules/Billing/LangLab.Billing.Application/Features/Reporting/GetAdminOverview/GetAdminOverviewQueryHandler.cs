using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Features.Reporting.GetAdminOverview;

public sealed class GetAdminOverviewQueryHandler(
    PlanTokenLimits limits, TranslationLimits translations,
    IBillingReports repository,
    IPaymentGateway paymentGateway)
{
    public async Task<AdminBillingOverviewDto> HandleAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        var subs = await repository.GetRecentSubscriptionsAsync(30, cancellationToken);
        var invoices = await repository.GetRecentInvoicesAsync(30, cancellationToken);
        var totalActiveSubs = await repository.CountActiveSubscriptionsAsync(cancellationToken);
        var totalPaidRevenueCents = await repository.SumPaidRevenueCentsAsync(cancellationToken);

        return new AdminBillingOverviewDto(
            Plans: plans.Select(plan => MapPlan(plan, limits, translations)).ToArray(),
            RecentSubscriptions: subs.Select(MapSubscription).ToArray(),
            RecentInvoices: invoices.Select(MapInvoice).ToArray(),
            TotalActiveSubscriptions: totalActiveSubs,
            TotalPaidRevenueCents: totalPaidRevenueCents,
            PaymentProvider: paymentGateway.ProviderName);
    }
}
