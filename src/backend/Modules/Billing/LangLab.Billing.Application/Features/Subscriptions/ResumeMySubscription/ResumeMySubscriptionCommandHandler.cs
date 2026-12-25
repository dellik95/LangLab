using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Subscriptions.ResumeMySubscription;

public sealed class ResumeMySubscriptionCommandHandler(
    ISubscriptionStore repository)
{
    public async Task<Outcome<SubscriptionDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active || !sub.CancelAtPeriodEnd)
        {
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.SubscriptionNotResumable, "Only an active subscription scheduled for cancellation can be resumed.");
        }

        return (DomainFailure)new ConflictFailure(BillingErrorCodes.PortalRequired,
            "Manage this subscription through the payment provider portal.");
    }
}
