using LangLab.Billing.Application;
using LangLab.Billing.Domain.Constants;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class DisabledPaymentGateway : IPaymentGateway
{
    public string ProviderName => BillingProviders.Unconfigured;
    public bool IsEnabled => false;
    public bool SupportsEmbeddedCheckout => false;

    public Task<PaymentGatewayCheckoutResult> GetEmbeddedCheckoutAsync(string sessionId, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Embedded checkout is disabled.");

    public Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Online payments are disabled because Stripe is not configured.");

    public Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("The billing portal is disabled because Stripe is not configured.");

    public Task<bool> ConfirmDeletionCancellationAsync(string subscriptionId, string customerId, CancellationToken ct) => Task.FromResult(false);

    public bool VerifyWebhookSignature(string rawPayload, string? signatureHeader) => false;
}
