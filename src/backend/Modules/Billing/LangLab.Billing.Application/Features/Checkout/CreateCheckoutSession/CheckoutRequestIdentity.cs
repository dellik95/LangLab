using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Domain.Constants;

namespace LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;

internal sealed record CheckoutRequestIdentity(string KeyHash, string RequestHash, bool Embedded)
{
    internal static CheckoutRequestIdentity? Create(string? key, CreateCheckoutRequest request)
    {
        if (string.IsNullOrEmpty(key) || key.Length > BillingLimits.IdempotencyKeyMaxLength
            || key.Any(ch => ch is < '!' or > '~' or ',')) return null;

        var canonical = request with
        {
            PlanCode = request.PlanCode?.Trim().ToLowerInvariant() ?? string.Empty,
            BillingCycle = request.BillingCycle?.Trim().ToLowerInvariant() ?? string.Empty,
            CountryCode = request.CountryCode?.Trim().ToUpperInvariant(),
            VatNumber = request.VatNumber?.Trim().ToUpperInvariant(),
            DarkMode = request.Embedded && request.DarkMode,
            SuccessUrl = request.SuccessUrl?.Trim(),
            CancelUrl = request.CancelUrl?.Trim()
        };
        // The default (hosted) mode is omitted so pre-upgrade request hashes stay valid.
        return new(Hash(Encoding.UTF8.GetBytes(key)), Hash(JsonSerializer.SerializeToUtf8Bytes(canonical)), request.Embedded);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
