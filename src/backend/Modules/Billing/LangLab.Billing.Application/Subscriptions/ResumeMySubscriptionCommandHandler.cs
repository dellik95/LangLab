using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Subscriptions;

public sealed class ResumeMySubscriptionCommandHandler(
    ISubscriptionStore repository,
    IClock clock)
{
    public async Task<Outcome<SubscriptionDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active || !sub.CancelAtPeriodEnd)
        {
            return (DomainFailure)new ConflictFailure("SUBSCRIPTION_NOT_RESUMABLE", "Only an active subscription scheduled for cancellation can be resumed.");
        }

        if (sub.Provider != BillingProviders.Development)
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.PortalRequired,
                "Manage this subscription through the payment provider portal.");

        sub.Resume(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }
}
