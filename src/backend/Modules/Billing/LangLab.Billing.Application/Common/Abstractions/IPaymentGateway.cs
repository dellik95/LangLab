namespace LangLab.Billing.Application;

public interface IPaymentGateway
{
    string ProviderName { get; }
    bool IsEnabled => true;
    bool SupportsEmbeddedCheckout { get; }

    Task<PaymentGatewayCheckoutResult> GetEmbeddedCheckoutAsync(string sessionId, CancellationToken cancellationToken);

    Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default);

    Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default);

    Task<bool> ConfirmDeletionCancellationAsync(string subscriptionId, string customerId, CancellationToken ct);

    bool VerifyWebhookSignature(string rawPayload, string? signatureHeader);
}
