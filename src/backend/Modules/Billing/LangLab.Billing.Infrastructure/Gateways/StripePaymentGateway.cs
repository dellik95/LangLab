using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Application.Webhooks;
using LangLab.Billing.Domain.Constants;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Application;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

public sealed class StripePaymentGateway(
    IHttpClientFactory httpClientFactory,
    IOptions<BillingOptions> options) : IPaymentGateway, IStripeEventSource
{
    internal const string ClientName = "StripeApi";
    private const string AnnualInterval = "year";
    private const string MonthlyInterval = "month";
    private const string CheckoutKeyPrefix = "langlab-checkout-";
    private const string SubscriptionPrefix = "sub_";
    private const string ApiRoot = "https://api.stripe.com/v1";
    private const string EventsEndpoint = ApiRoot + "/events";
    private const string EventPrefix = "evt_";
    private const string SubscriptionsEndpoint = ApiRoot + "/subscriptions";
    private const string CheckoutEndpoint = ApiRoot + "/checkout/sessions";
    private const string PortalEndpoint = ApiRoot + "/billing_portal/sessions";
    private const string SessionUrlField = "url";
    private const string AuthorizationScheme = "Bearer";

    private readonly StripeGatewayOptions _stripe = options.Value.Stripe;

    public string ProviderName => BillingProviders.Stripe;

    private HttpClient CreateAuthorizedClient()
    {
        var client = httpClientFactory.CreateClient(ClientName);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(AuthorizationScheme, _stripe.SecretKey);
        return client;
    }

    public async Task<JsonElement?> RetrieveAsync(string eventId, CancellationToken ct)
    {
        if (!eventId.StartsWith(EventPrefix, StringComparison.Ordinal) ||
            eventId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) return null;

        using var client = CreateAuthorizedClient();
        using var response = await client.GetAsync($"{EventsEndpoint}/{eventId}", ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var payload = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return payload.RootElement.Clone();
    }

    public async Task<bool> ConfirmDeletionCancellationAsync(string subscriptionId, string customerId, CancellationToken ct)
    {
        if (!subscriptionId.StartsWith(SubscriptionPrefix, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(customerId))
            return false;

        using var client = CreateAuthorizedClient();
        var url = $"{SubscriptionsEndpoint}/{Uri.EscapeDataString(subscriptionId)}";
        bool Matches(JsonElement obj) =>
            obj.GetProperty(WebhookFields.Id).GetString() == subscriptionId && obj.GetProperty(WebhookFields.Customer).GetString() == customerId;
        using var current = await client.GetAsync(url, ct);
        if (!current.IsSuccessStatusCode) return false;
        using var state = JsonDocument.Parse(await current.Content.ReadAsStringAsync(ct));
        if (!Matches(state.RootElement)) return false;
        if (state.RootElement.GetProperty(WebhookFields.Status).GetString() == ProviderSubscriptionStates.Canceled) return true;

        using var response = await client.DeleteAsync(url, ct);
        if (!response.IsSuccessStatusCode) return false;
        using var confirmation = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return Matches(confirmation.RootElement) && confirmation.RootElement.GetProperty(WebhookFields.Status).GetString() == ProviderSubscriptionStates.Canceled;
    }

    public async Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        using var client = CreateAuthorizedClient();

        var billingAddressCollection = string.Equals(_stripe.BillingAddressCollection, "required", StringComparison.OrdinalIgnoreCase)
            ? "required"
            : "auto";

        var form = new Dictionary<string, string>
        {
            ["mode"] = "subscription",
            [WebhookFields.ClientReferenceId] = request.UserId.ToString(),
            [$"{WebhookFields.Metadata}[{WebhookFields.CheckoutIntentId}]"] = request.IntentId.ToString("N"),
            ["billing_address_collection"] = billingAddressCollection,
            ["locale"] = "auto",
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl,
            [$"{WebhookFields.Metadata}[{WebhookFields.UserId}]"] = request.UserId.ToString(),
            [$"{WebhookFields.Metadata}[{WebhookFields.PlanCode}]"] = request.PlanCode,
            ["subscription_data[metadata][userId]"] = request.UserId.ToString(),
            ["subscription_data[metadata][planCode]"] = request.PlanCode
        };

        var hasExistingCustomer = !string.IsNullOrWhiteSpace(request.ExistingExternalCustomerId);
        if (hasExistingCustomer)
        {
            form["customer"] = request.ExistingExternalCustomerId!.Trim();
        }
        else
        {
            form["customer_email"] = request.UserEmail;
        }

        // Dynamic payment methods are controlled from Stripe Dashboard unless a specific PMC ID is configured.
        // Intentionally never hardcoding payment_method_types so Dashboard changes (Apple Pay, Google Pay,
        // Card, Link, SEPA, BLIK, etc.) take effect immediately without redeploys.
        if (!string.IsNullOrWhiteSpace(_stripe.PaymentMethodConfigurationId))
        {
            form["payment_method_configuration"] = _stripe.PaymentMethodConfigurationId.Trim();
        }

        if (_stripe.AllowPromotionCodes)
        {
            form["allow_promotion_codes"] = "true";
        }

        if (_stripe.AutomaticTaxEnabled)
        {
            form["automatic_tax[enabled]"] = "true";
            if (hasExistingCustomer)
            {
                form["customer_update[address]"] = "auto";
            }
        }

        if (_stripe.TaxIdCollectionEnabled)
        {
            form["tax_id_collection[enabled]"] = "true";
            if (hasExistingCustomer)
            {
                form["customer_update[name]"] = "auto";
            }
        }

        if (_stripe.PhoneNumberCollectionEnabled)
        {
            form["phone_number_collection[enabled]"] = "true";
        }

        if (_stripe.RequireTermsOfServiceConsent)
        {
            form["consent_collection[terms_of_service]"] = "required";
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
            form["line_items[0][price_data][unit_amount]"] = request.TotalAmountCents.ToString(System.Globalization.CultureInfo.InvariantCulture);
            form["line_items[0][price_data][recurring][interval]"] = request.BillingCycle == BillingCycle.Annual ? AnnualInterval : MonthlyInterval;
            form["line_items[0][quantity]"] = "1";
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, CheckoutEndpoint)
        {
            Content = new FormUrlEncodedContent(form)
        };
        message.Headers.Add(CheckoutHeaders.IdempotencyKey, $"{CheckoutKeyPrefix}{request.IntentId:N}");
        using var response = await client.SendAsync(message, cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureStripeSuccess(response, body, "checkout session");

        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty(WebhookFields.Id).GetString()!;
        var url = doc.RootElement.GetProperty(SessionUrlField).GetString()!;

        var expiry = doc.RootElement.TryGetProperty(WebhookFields.ExpiresAt, out var expires)
            && expires.ValueKind == JsonValueKind.Number && expires.TryGetInt64(out var seconds)
            && seconds > 0 && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            ? DateTimeOffset.FromUnixTimeSeconds(seconds) : (DateTimeOffset?)null;
        return new PaymentGatewayCheckoutResult(ProviderName, id, url, expiry);
    }

    public async Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        using var client = CreateAuthorizedClient();

        var form = new Dictionary<string, string>
        {
            ["customer"] = externalCustomerId,
            ["return_url"] = returnUrl
        };

        using var response = await client.PostAsync(
            PortalEndpoint,
            new FormUrlEncodedContent(form),
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureStripeSuccess(response, body, "billing portal session");

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty(SessionUrlField).GetString() ?? returnUrl;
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
