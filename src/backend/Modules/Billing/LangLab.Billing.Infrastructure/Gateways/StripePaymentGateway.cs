using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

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
            ["metadata[userId]"] = request.UserId.ToString(),
            ["metadata[planCode]"] = request.PlanCode,
            ["subscription_data[metadata][userId]"] = request.UserId.ToString(),
            ["subscription_data[metadata][planCode]"] = request.PlanCode
        };

        if (_stripe.AutomaticTaxEnabled)
        {
            form["automatic_tax[enabled]"] = "true";
        }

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
        EnsureStripeSuccess(response, body, "checkout session");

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
        EnsureStripeSuccess(response, body, "billing portal session");

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("url").GetString() ?? returnUrl;
    }

    private static void EnsureStripeSuccess(HttpResponseMessage response, string body, string operation)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string? errorMessage = null;
        try
        {
            using var errDoc = JsonDocument.Parse(body);
            if (errDoc.RootElement.TryGetProperty("error", out var errObj)
                && errObj.TryGetProperty("message", out var msgEl))
            {
                errorMessage = msgEl.GetString();
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON error payloads
        }

        throw new InvalidOperationException(
            $"Stripe {operation} request failed with HTTP {(int)response.StatusCode}" +
            (string.IsNullOrWhiteSpace(errorMessage) ? "." : $": {errorMessage}"));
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
