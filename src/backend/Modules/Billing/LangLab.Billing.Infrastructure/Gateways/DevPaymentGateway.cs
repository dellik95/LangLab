using LangLab.Billing.Domain.Constants;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class DevPaymentGateway : IPaymentGateway
{
    public string ProviderName => BillingProviders.Development;
    public bool IsDevMode => true;

    public Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var sessionId = $"cs_dev_{Guid.NewGuid():N}"[..28];
        var resolvedUrl = request.SuccessUrl.Contains("{CHECKOUT_SESSION_ID}", StringComparison.Ordinal)
            ? request.SuccessUrl.Replace("{CHECKOUT_SESSION_ID}", sessionId, StringComparison.Ordinal) + "&dev=1"
            : $"{request.SuccessUrl}?session_id={sessionId}&dev=1";

        return Task.FromResult(new PaymentGatewayCheckoutResult(ProviderName, sessionId, resolvedUrl, IsDevMode: true));
    }

    public Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default) =>
        Task.FromResult($"{returnUrl}?portal=dev");

    public bool VerifyWebhookSignature(string rawPayload, string? signatureHeader) => true;
}
