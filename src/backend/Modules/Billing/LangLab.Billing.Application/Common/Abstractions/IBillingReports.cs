using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IBillingReports
{
    Task<IReadOnlyList<BillingPlan>> GetActivePlansAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Subscription>> GetRecentSubscriptionsAsync(int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Invoice>> GetRecentInvoicesAsync(int limit, CancellationToken cancellationToken = default);
    Task<int> CountActiveSubscriptionsAsync(CancellationToken cancellationToken = default);
    Task<long> SumPaidRevenueCentsAsync(CancellationToken cancellationToken = default);
}
