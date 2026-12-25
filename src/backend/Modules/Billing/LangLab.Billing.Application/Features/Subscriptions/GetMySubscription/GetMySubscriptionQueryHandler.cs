using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Features.Subscriptions.GetMySubscription;

public sealed class GetMySubscriptionQueryHandler(ISubscriptionStore repository)
{
    public async Task<SubscriptionDto?> HandleAsync(
        Guid userId,
        CancellationToken cancellationToken = default,
        string? checkoutSessionId = null)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        // An older active subscription must never confirm a different, pending checkout.
        if (sub is null || (checkoutSessionId is not null &&
            (string.IsNullOrWhiteSpace(checkoutSessionId) ||
             !string.Equals(sub.CheckoutSessionId, checkoutSessionId, StringComparison.Ordinal))))
        {
            return null;
        }

        return MapSubscription(sub) with
        {
            PlanSyncPending = await repository.IsPlanSyncPendingAsync(userId, cancellationToken)
        };
    }
}
