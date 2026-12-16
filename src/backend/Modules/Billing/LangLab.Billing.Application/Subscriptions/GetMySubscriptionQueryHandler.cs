using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Subscriptions;

public sealed class GetMySubscriptionQueryHandler(ISubscriptionStore repository)
{
    public async Task<SubscriptionDto?> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        return sub is null ? null : MapSubscription(sub) with
        {
            PlanSyncPending = await repository.IsPlanSyncPendingAsync(userId, cancellationToken)
        };
    }
}
