using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Subscriptions.CreatePortalSession;

public sealed class CreatePortalSessionCommandHandler(
    IBillingAccountReader repository,
    IPaymentGateway paymentGateway)
{
    public async Task<Outcome<PortalSessionDto>> HandleAsync(
        Guid userId,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.IsEnabled)
            return (DomainFailure)new ForbiddenFailure(BillingErrorCodes.PaymentsDisabled, "Online payments are disabled.");

        var customer = await repository.FindCustomerByUserIdAsync(userId, cancellationToken);
        if (customer is not { IsAnonymized: false } ||
            customer.LinkedCustomerId(paymentGateway.ProviderName) is not { } customerId)
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.CustomerNotLinked,
                "This account does not have a linked billing customer.");

        var returnUrl = $"{publicBaseUrl.TrimEnd('/')}/app/profile?tab=billing";
        var url = await paymentGateway.CreateCustomerPortalUrlAsync(customerId, returnUrl, cancellationToken);
        return new PortalSessionDto(url, paymentGateway.ProviderName);
    }
}
