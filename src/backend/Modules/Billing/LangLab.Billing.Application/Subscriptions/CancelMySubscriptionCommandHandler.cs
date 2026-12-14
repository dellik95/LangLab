using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Subscriptions;

public sealed class CancelMySubscriptionCommandHandler(
    IBillingRepository repository,
    IClock clock)
{
    public async Task<Outcome<SubscriptionDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.SubscriptionNotFound, "No active subscription found.");
        }

        if (sub.Provider != "dev")
            return (DomainFailure)new ConflictFailure("billing.portal_required",
                "Manage this subscription through the payment provider portal.");

        sub.ScheduleCancelAtPeriodEnd(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }
}
