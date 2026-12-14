using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class WithdrawalConsent : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public Guid SubscriptionId { get; private set; }
    public string CheckoutSessionId { get; private set; } = string.Empty;
    public string CountryCode { get; private set; } = "UA";
    public decimal VatRatePercent { get; private set; }
    public bool WaiverAccepted { get; private set; }
    public string WaiverTextVersion { get; private set; } = "eu-crd-art16m-v1";
    public string? MaskedIp { get; private set; }
    public DateTimeOffset AcceptedAtUtc { get; private set; }

    private WithdrawalConsent() { }

    public static WithdrawalConsent Create(
        Guid userId,
        Guid subscriptionId,
        string checkoutSessionId,
        string countryCode,
        decimal vatRatePercent,
        string? maskedIp,
        DateTimeOffset acceptedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        SubscriptionId = subscriptionId,
        CheckoutSessionId = checkoutSessionId,
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant(),
        VatRatePercent = vatRatePercent,
        WaiverAccepted = true,
        WaiverTextVersion = "eu-crd-art16m-v1",
        MaskedIp = maskedIp,
        AcceptedAtUtc = acceptedAtUtc
    };
}
