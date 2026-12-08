using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Reporting;

public sealed class BillingOverviewHandler(IBillingRepository repository, IPaymentGateway paymentGateway)
{
    public async Task<IReadOnlyList<BillingPlanDto>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        return plans.Select(MapPlan).ToArray();
    }

    public async Task<AdminBillingOverviewDto> GetAdminOverviewAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        var subs = await repository.GetRecentSubscriptionsAsync(30, cancellationToken);
        var invoices = await repository.GetRecentInvoicesAsync(30, cancellationToken);
        var totalActiveSubs = await repository.CountActiveSubscriptionsAsync(cancellationToken);
        var totalPaidRevenueCents = await repository.SumPaidRevenueCentsAsync(cancellationToken);

        return new AdminBillingOverviewDto(
            Plans: plans.Select(MapPlan).ToArray(),
            RecentSubscriptions: subs.Select(MapSubscription).ToArray(),
            RecentInvoices: invoices.Select(MapInvoice).ToArray(),
            TotalActiveSubscriptions: totalActiveSubs,
            TotalPaidRevenueCents: totalPaidRevenueCents,
            PaymentProvider: paymentGateway.ProviderName);
    }
}
