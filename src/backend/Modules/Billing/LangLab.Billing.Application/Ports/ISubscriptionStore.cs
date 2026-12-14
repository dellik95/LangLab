using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface ISubscriptionStore : IBillingAccountReader
{
    Task<Subscription?> FindLatestSubscriptionForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}
