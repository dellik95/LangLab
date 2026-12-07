using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";
    public string Provider { get; init; } = "Stripe";
    public bool AllowDevPayments { get; init; } = false;
    public StripeGatewayOptions Stripe { get; init; } = new();
}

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

public sealed class StripeGatewayOptions
{
    public string? SecretKey { get; init; }
    public string? WebhookSecret { get; init; }
}

public sealed class DevPaymentGateway : IPaymentGateway
{
    public string ProviderName => "dev";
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

public sealed class StripePaymentGateway(
    IHttpClientFactory httpClientFactory,
    IOptions<BillingOptions> options) : IPaymentGateway
{
    private readonly StripeGatewayOptions _stripe = options.Value.Stripe;

    public string ProviderName => "stripe";
    public bool IsDevMode => false;

    public async Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        using var client = httpClientFactory.CreateClient("StripeApi");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _stripe.SecretKey);

        var form = new Dictionary<string, string>
        {
            ["mode"] = "subscription",
            ["customer_email"] = request.UserEmail,
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl,
            ["automatic_tax[enabled]"] = "true",
            ["metadata[userId]"] = request.UserId.ToString(),
            ["metadata[planCode]"] = request.PlanCode
        };

        if (!string.IsNullOrWhiteSpace(request.StripePriceId))
        {
            form["line_items[0][price]"] = request.StripePriceId;
            form["line_items[0][quantity]"] = "1";
        }
        else
        {
            form["line_items[0][price_data][currency]"] = request.Currency.ToLowerInvariant();
            form["line_items[0][price_data][product_data][name]"] = $"LangLab {request.PlanName}";
            form["line_items[0][price_data][unit_amount]"] = request.TotalAmountCents.ToString();
            form["line_items[0][price_data][recurring][interval]"] = request.BillingCycle == "annual" ? "year" : "month";
            form["line_items[0][quantity]"] = "1";
        }

        using var response = await client.PostAsync(
            "https://api.stripe.com/v1/checkout/sessions",
            new FormUrlEncodedContent(form),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("id").GetString()!;
        var url = doc.RootElement.GetProperty("url").GetString()!;

        return new PaymentGatewayCheckoutResult(ProviderName, id, url, IsDevMode: false);
    }

    public async Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        using var client = httpClientFactory.CreateClient("StripeApi");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _stripe.SecretKey);

        var form = new Dictionary<string, string>
        {
            ["customer"] = externalCustomerId,
            ["return_url"] = returnUrl
        };

        using var response = await client.PostAsync(
            "https://api.stripe.com/v1/billing_portal/sessions",
            new FormUrlEncodedContent(form),
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("url").GetString() ?? returnUrl;
    }

    public bool VerifyWebhookSignature(string rawPayload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_stripe.WebhookSecret) || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        string? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0] == "t") timestamp = kv[1];
            if (kv[0] == "v1") signatures.Add(kv[1]);
        }

        if (string.IsNullOrWhiteSpace(timestamp) || signatures.Count == 0)
        {
            return false;
        }

        // Enforce Stripe 5-minute replay tolerance window
        if (!long.TryParse(timestamp, out var tsSeconds)
            || Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - tsSeconds) > 300)
        {
            return false;
        }

        var signedPayload = $"{timestamp}.{rawPayload}";
        var keyBytes = Encoding.UTF8.GetBytes(_stripe.WebhookSecret);
        var computed = Convert.ToHexString(HMACSHA256.HashData(keyBytes, Encoding.UTF8.GetBytes(signedPayload))).ToLowerInvariant();
        var computedBytes = Encoding.ASCII.GetBytes(computed);

        foreach (var sig in signatures)
        {
            var sigBytes = Encoding.ASCII.GetBytes(sig.ToLowerInvariant());
            if (sigBytes.Length == computedBytes.Length && CryptographicOperations.FixedTimeEquals(sigBytes, computedBytes))
            {
                return true;
            }
        }

        return false;
    }
}
