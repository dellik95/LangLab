using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Billing.Application.Payments;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Checkout;

public sealed class CompleteDevCheckoutCommandHandler(
    IBillingAccountReader repository,
    IPaymentGateway paymentGateway,
    PaymentSettlement settlement)
{
    public async Task<Outcome<SubscriptionDto>> HandleAsync(
        Guid userId,
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.IsDevMode)
        {
            return (DomainFailure)new ForbiddenFailure(
                "DEV_PAYMENTS_DISABLED",
                "Dev checkout completion is disabled on this environment.");
        }

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return (DomainFailure)ValidationFailure.ForField("sessionId", "Checkout session ID is required.", BillingErrorCodes.InvalidCheckoutSession);
        }

        var subscription = await repository.FindSubscriptionByCheckoutSessionIdAsync(paymentGateway.ProviderName, sessionId.Trim(), cancellationToken);
        if (subscription is null || subscription.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.InvalidCheckoutSession, "Checkout session not found.");
        }

        if (subscription.Status == SubscriptionStatus.Incomplete)
        {
            await settlement.StageActivationAsync(subscription, $"evt_dev_{sessionId}", cancellationToken);
            var messageId = Guid.CreateVersion7();
            if (!await settlement.CommitAsync(subscription.Id, messageId, cancellationToken))
            {
                return (DomainFailure)new ConflictFailure(BillingErrorCodes.InvalidCheckoutSession, "Checkout changed. Retry the request.");
            }
            await settlement.DeliverAsync(messageId, cancellationToken);
        }

        return MapSubscription(subscription) with { PlanSyncPending = await repository.IsPlanSyncPendingAsync(userId, cancellationToken) };
    }
}
