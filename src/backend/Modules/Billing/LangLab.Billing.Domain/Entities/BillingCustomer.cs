using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingCustomer : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ExternalCustomerId { get; private set; } = string.Empty;
    public string CountryCode { get; private set; } = "UA";
    public string? VatNumber { get; private set; }
    public string BillingName { get; private set; } = string.Empty;
    public string BillingEmail { get; private set; } = string.Empty;
    public bool IsAnonymized { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private const string StripeCustomerPrefix = "cus_";
    private const int LegacyPlaceholderLength = 20;

    private BillingCustomer() { }

    public static string PendingReference(Guid userId) => $"pending_{userId:N}";

    public string? LinkedCustomerId(string provider)
    {
        if (Provider != BillingProviders.Stripe || !Provider.Equals(provider, StringComparison.OrdinalIgnoreCase)
            || !ExternalCustomerId.StartsWith(StripeCustomerPrefix, StringComparison.Ordinal)
            || ExternalCustomerId.Length == StripeCustomerPrefix.Length)
            return null;

        // Older pending accounts used a truncated user ID that looked like a Stripe customer.
        var legacyReference = $"{StripeCustomerPrefix}{UserId:N}"[..LegacyPlaceholderLength];
        return ExternalCustomerId == legacyReference ? null : ExternalCustomerId;
    }

    public static BillingCustomer Create(
        Guid userId,
        string provider,
        string externalCustomerId,
        string countryCode,
        string? vatNumber,
        string billingName,
        string billingEmail,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalCustomerId = externalCustomerId.Trim(),
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant(),
        VatNumber = string.IsNullOrWhiteSpace(vatNumber) ? null : vatNumber.Trim().ToUpperInvariant(),
        BillingName = billingName.Trim(),
        BillingEmail = billingEmail.Trim(),
        IsAnonymized = false,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc
    };

    public void UpdateTaxProfile(string countryCode, string? vatNumber, string billingName, string billingEmail, DateTimeOffset nowUtc)
    {
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? CountryCode : countryCode.Trim().ToUpperInvariant();
        VatNumber = string.IsNullOrWhiteSpace(vatNumber) ? null : vatNumber.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(billingName)) BillingName = billingName.Trim();
        if (!string.IsNullOrWhiteSpace(billingEmail)) BillingEmail = billingEmail.Trim();
        UpdatedAtUtc = nowUtc;
    }

    public void LinkExternalCustomer(string provider, string externalCustomerId, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(externalCustomerId)) return;
        if (!string.IsNullOrWhiteSpace(provider)) Provider = provider.Trim().ToLowerInvariant();
        ExternalCustomerId = externalCustomerId.Trim();
        UpdatedAtUtc = nowUtc;
    }

    public void AnonymizePii(DateTimeOffset nowUtc)
    {
        BillingName = "Deleted Customer (GDPR)";
        BillingEmail = $"deleted-{UserId:N}@anonymized.local";
        VatNumber = null;
        IsAnonymized = true;
        UpdatedAtUtc = nowUtc;
    }
}
