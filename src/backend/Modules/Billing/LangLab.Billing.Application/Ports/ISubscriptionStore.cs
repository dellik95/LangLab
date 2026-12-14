using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface ISubscriptionStore : IBillingAccountReader, IBillingChanges
{
    Task<Subscription?> FindLatestSubscriptionForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
