namespace LangLab.Billing.Application.Features.Checkout.GetBillingStatus;

public sealed class GetBillingStatusQueryHandler(IPaymentGateway paymentGateway, TeamSalesContact sales)
{
    public Task<BillingStatusDto> HandleAsync() =>
        Task.FromResult(new BillingStatusDto(paymentGateway.ProviderName, paymentGateway.IsEnabled,
            paymentGateway.SupportsEmbeddedCheckout, sales.Email));
}
