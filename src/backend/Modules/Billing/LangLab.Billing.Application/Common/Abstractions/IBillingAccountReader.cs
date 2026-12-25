using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IBillingAccountReader
{
    Task<BillingPlan?> FindPlanByCodeAsync(string planCode, CancellationToken cancellationToken = default);
    Task<BillingCustomer?> FindCustomerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByCheckoutSessionIdAsync(string provider, string sessionId, CancellationToken cancellationToken = default);
    Task<bool> IsPlanSyncPendingAsync(Guid userId, CancellationToken cancellationToken);
}
