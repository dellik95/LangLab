using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

/// <summary>One user request, one pending subscription and one provider idempotency key.</summary>
public sealed class CheckoutIntent : Entity<Guid>
{
    // Stay inside Stripe's minimum retention period even if a response was lost.
    public static readonly TimeSpan ReplayWindow = TimeSpan.FromHours(23);
    private static readonly TimeSpan AttemptLifetime = TimeSpan.FromMinutes(2);

    public Guid UserId { get; private set; }
    public string KeyHash { get; private set; } = null!;
    public string RequestHash { get; private set; } = null!;
    public Subscription Subscription { get; private set; } = null!;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset RetryUntilUtc { get; private set; }
    public DateTimeOffset? AttemptUntilUtc { get; private set; }
    public string? CheckoutUrl { get; private set; }
    public string? MaskedIp { get; private set; }
    public string CountryCode { get; private set; } = null!;
    public decimal VatRatePercent { get; private set; }
    public int SubtotalCents { get; private set; }
    public int VatAmountCents { get; private set; }
    public bool ReverseChargeApplied { get; private set; }
    public Guid Version { get; private set; }

    private CheckoutIntent() { }

    public static CheckoutIntent Start(Guid userId, string keyHash, string requestHash, string planCode,
        BillingCycle cycle, string provider, VatBreakdown vat, string? maskedIp, DateTimeOffset now)
    {
        var subscription = Subscription.CreatePending(userId, planCode, cycle, provider, null, now);
        return new CheckoutIntent
        {
            Id = subscription.Id, UserId = userId, KeyHash = keyHash, RequestHash = requestHash,
            Subscription = subscription, CreatedAtUtc = now, RetryUntilUtc = now + ReplayWindow,
            CountryCode = vat.CountryCode, VatRatePercent = vat.VatRatePercent, SubtotalCents = vat.SubtotalCents,
            VatAmountCents = vat.VatAmountCents, ReverseChargeApplied = vat.ReverseChargeApplied,
            MaskedIp = maskedIp, AttemptUntilUtc = now + AttemptLifetime, Version = Guid.CreateVersion7()
        };
    }

    public bool CanReplay(DateTimeOffset now) =>
        now < RetryUntilUtc && Subscription.CancellationRequestId is null && Subscription.UserId == UserId;

    public bool TryResume(DateTimeOffset now)
    {
        if (!CanReplay(now) || AttemptUntilUtc > now || Subscription.CheckoutSessionId is not null) return false;
        AttemptUntilUtc = now + AttemptLifetime;
        Version = Guid.CreateVersion7();
        return true;
    }

    public void ReleaseAttempt()
    {
        AttemptUntilUtc = null;
        Version = Guid.CreateVersion7();
    }

    public WithdrawalConsent? AttachSession(string sessionId, string? url = null, DateTimeOffset? expiresAt = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > BillingLimits.ExternalIdMaxLength
            || sessionId != sessionId.Trim() || Subscription.UserId != UserId)
            throw new ArgumentException("Invalid checkout reference.", nameof(sessionId));

        WithdrawalConsent? consent = null;
        if (Subscription.CheckoutSessionId is null)
        {
            Subscription.BindCheckoutSession(sessionId);
            consent = WithdrawalConsent.Create(UserId, Id, sessionId, CountryCode, VatRatePercent, MaskedIp, CreatedAtUtc);
            MaskedIp = null;
        }
        else if (Subscription.CheckoutSessionId != sessionId)
        {
            throw new InvalidOperationException("The checkout is already bound to another session.");
        }

        CheckoutUrl ??= url;
        if (expiresAt is { } expiry && expiry < RetryUntilUtc) RetryUntilUtc = expiry;
        ReleaseAttempt();
        return consent;
    }

    public void ForgetTransientData()
    {
        MaskedIp = null;
        CheckoutUrl = null;
        ReleaseAttempt();
    }
}
