using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Subscriptions.CancelMySubscription;

public sealed class CancelMySubscriptionCommandHandler(
    ISubscriptionStore repository)
{
    public async Task<Outcome<SubscriptionDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.SubscriptionNotFound, "No active subscription found.");
        }

        return (DomainFailure)new ConflictFailure(BillingErrorCodes.PortalRequired,
            "Manage this subscription through the payment provider portal.");
    }
}
