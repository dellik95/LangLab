
namespace LangLab.Billing.Application.Subscriptions;

public sealed class CreatePortalSessionCommandHandler(
    IBillingAccountReader repository,
    IPaymentGateway paymentGateway)
{
    public async Task<PortalSessionDto> HandleAsync(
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
