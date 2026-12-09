using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Billing.Application.Payments;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Checkout;

public sealed class CompleteDevCheckoutCommandHandler(
    IBillingRepository repository,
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

        var subscription = await repository.FindSubscriptionByCheckoutSessionIdAsync(sessionId.Trim(), cancellationToken);
        if (subscription is null || subscription.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.InvalidCheckoutSession, "Checkout session not found.");
        }

        if (subscription.Status == SubscriptionStatus.Active)
        {
            return MapSubscription(subscription);
        }

        await settlement.ActivateSubscriptionAndIssueInvoiceAsync(subscription, $"evt_dev_{sessionId}", cancellationToken);
        return MapSubscription(subscription);
    }
}
