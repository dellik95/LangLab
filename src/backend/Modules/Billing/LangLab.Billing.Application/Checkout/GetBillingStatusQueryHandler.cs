
namespace LangLab.Billing.Application.Checkout;

public sealed class GetBillingStatusQueryHandler(IPaymentGateway paymentGateway)
{
    public BillingStatusDto Handle() =>
        new(paymentGateway.ProviderName, paymentGateway.IsEnabled, paymentGateway.IsDevMode);
}
