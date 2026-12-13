using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class DisabledPaymentGateway : IPaymentGateway
{
    public string ProviderName => "stripe_unconfigured";
    public bool IsDevMode => false;
    public bool IsEnabled => false;

    public Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("Online payments are disabled because Stripe is not configured.");

    public Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(returnUrl);

    public bool VerifyWebhookSignature(string rawPayload, string? signatureHeader) => false;
}
