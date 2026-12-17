namespace LangLab.Billing.Application.Checkout;

public sealed class GetBillingStatusQueryHandler(IPaymentGateway paymentGateway, TeamSalesContact sales)
{
    public Task<BillingStatusDto> HandleAsync() =>
        Task.FromResult(new BillingStatusDto(paymentGateway.ProviderName, paymentGateway.IsEnabled,
            paymentGateway.SupportsEmbeddedCheckout, sales.Email));
}
