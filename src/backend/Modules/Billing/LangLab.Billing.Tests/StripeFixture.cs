using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Gateways;
using Microsoft.Extensions.Options;

namespace LangLab.TestFixtures;

internal sealed class StripeFixture : IHttpClientFactory
{
    internal const string Provider = BillingProviders.Stripe;
    private const string SigningKey = "whsec_local_fixture_only";

    public static StripePaymentGateway Gateway(IHttpClientFactory? factory = null, string? publishableKey = null) => new(factory ?? new StripeFixture(),
        Options.Create(new BillingOptions
        {
            Stripe = new StripeGatewayOptions { SecretKey = "sk_test_offline", WebhookSecret = SigningKey, PublishableKey = publishableKey }
        }));

    public static string Sign(string payload)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey),
            Encoding.UTF8.GetBytes($"{timestamp}.{payload}"));
        return $"t={timestamp},v1={Convert.ToHexStringLower(signature)}";
    }

    public HttpClient CreateClient(string name) => new(new CheckoutResponse());

    private sealed class CheckoutResponse : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (request.Method != HttpMethod.Post || request.RequestUri?.AbsolutePath != "/v1/checkout/sessions")
                throw new InvalidOperationException("Unexpected Stripe request in checkout fixture.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"cs_test_fixture","url":"https://checkout.example.invalid/session"}""")
            });
        }
    }
}
