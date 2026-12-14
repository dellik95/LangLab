using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IPaymentGateway
{
    string ProviderName { get; }
    bool IsDevMode { get; }
    bool IsEnabled => true;

    Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default);

    Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default);

    bool VerifyWebhookSignature(string rawPayload, string? signatureHeader);
}
