using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Subscriptions;

public sealed class SubscriptionHandler(IBillingRepository repository, IPaymentGateway paymentGateway, IClock clock)
{
    public async Task<SubscriptionDto?> GetMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        return sub is null ? null : MapSubscription(sub);
    }

    public async Task<Outcome<SubscriptionDto>> CancelMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.SubscriptionNotFound, "No active subscription found.");
        }

        sub.ScheduleCancelAtPeriodEnd(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    public async Task<Outcome<SubscriptionDto>> ResumeMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active || !sub.CancelAtPeriodEnd)
        {
            return (DomainFailure)new ConflictFailure("SUBSCRIPTION_NOT_RESUMABLE", "Only an active subscription scheduled for cancellation can be resumed.");
        }

        sub.Resume(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    public async Task<PortalSessionDto> CreatePortalSessionAsync(
        Guid userId,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var customer = await repository.FindCustomerByUserIdAsync(userId, cancellationToken);
        var returnUrl = $"{publicBaseUrl.TrimEnd('/')}/app/profile";
        var url = await paymentGateway.CreateCustomerPortalUrlAsync(
            customer?.ExternalCustomerId ?? $"cus_{userId:N}"[..20],
            returnUrl,
            cancellationToken);
        return new PortalSessionDto(url, paymentGateway.ProviderName);
    }
}
