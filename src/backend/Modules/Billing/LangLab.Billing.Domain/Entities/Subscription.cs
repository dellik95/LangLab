using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class Subscription : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string PlanCode { get; private set; } = "free";
    public BillingCycle BillingCycle { get; private set; } = BillingCycle.Monthly;
    public SubscriptionStatus Status { get; private set; } = SubscriptionStatus.Incomplete;
    public string Provider { get; private set; } = string.Empty;
    public string ExternalSubscriptionId { get; private set; } = string.Empty;
    public string? CheckoutSessionId { get; private set; }
    public DateTimeOffset CurrentPeriodStartUtc { get; private set; }
    public DateTimeOffset CurrentPeriodEndUtc { get; private set; }
    public DateTimeOffset? GracePeriodEndUtc { get; private set; }
    public DateTimeOffset? GraceExpiredAtUtc { get; private set; }
    public Guid? CancellationRequestId { get; private set; }
    public DateTimeOffset? NextCancellationAttemptUtc { get; private set; }
    public int CancellationAttempts { get; private set; }
    public bool CancelAtPeriodEnd { get; private set; }
    public DateTimeOffset? CanceledAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private Subscription() { }

    public static Subscription CreatePending(
        Guid userId,
        string planCode,
        BillingCycle cycle,
        string provider,
        string? checkoutSessionId,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        PlanCode = planCode.Trim().ToLowerInvariant(),
        BillingCycle = cycle,
        Status = SubscriptionStatus.Incomplete,
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalSubscriptionId = $"pending_{Guid.CreateVersion7():N}",
        CheckoutSessionId = checkoutSessionId,
        CurrentPeriodStartUtc = nowUtc,
        CurrentPeriodEndUtc = cycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1),
        CancelAtPeriodEnd = false,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc
    };

    internal void BindCheckoutSession(string sessionId)
    {
        if (Status != SubscriptionStatus.Incomplete || CheckoutSessionId is not null)
            throw new InvalidOperationException("Only a new subscription can be bound to a checkout.");
        CheckoutSessionId = sessionId;
    }

    public void Activate(string externalSubscriptionId, DateTimeOffset periodStartUtc, DateTimeOffset periodEndUtc, DateTimeOffset nowUtc)
    {
        ExternalSubscriptionId = string.IsNullOrWhiteSpace(externalSubscriptionId) ? ExternalSubscriptionId : externalSubscriptionId.Trim();
        Status = SubscriptionStatus.Active;
        if (CancellationRequestId.HasValue) NextCancellationAttemptUtc = nowUtc;
        CurrentPeriodStartUtc = periodStartUtc;
        CurrentPeriodEndUtc = periodEndUtc;
        GracePeriodEndUtc = null;
        GraceExpiredAtUtc = null;
        CancelAtPeriodEnd = false;
        CanceledAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    public bool TryConfirmCheckoutPeriod(Invoice invoice, DateTimeOffset start, DateTimeOffset end, DateTimeOffset nowUtc)
    {
        if (Status != SubscriptionStatus.Active || invoice.SubscriptionId != Id || invoice.UserId != UserId
            || invoice.Kind != InvoiceKind.Invoice || invoice.Status != InvoiceStatus.Paid
            || start >= end || end <= nowUtc) return false;
        if (CurrentPeriodStartUtc == start && CurrentPeriodEndUtc == end) return true;

        // Checkout estimates the first period at the instant it issues the local invoice.
        // Only replace that estimate, never a later renewal or a scheduled cancellation.
        if (CurrentPeriodStartUtc != invoice.IssuedAtUtc || start > CurrentPeriodStartUtc
            || start.ToUnixTimeSeconds() < CreatedAtUtc.ToUnixTimeSeconds() || end > CurrentPeriodEndUtc) return false;

        CurrentPeriodStartUtc = start;
        CurrentPeriodEndUtc = end;
        UpdatedAtUtc = nowUtc;
        return true;
    }

    public bool TryRecordPayment(DateTimeOffset periodEnd, DateTimeOffset nowUtc)
    {
        // An invoice confirms payment, but does not revoke a scheduled cancellation.
        // Never manufacture another billing period from the time of delivery.
        if (Status is not (SubscriptionStatus.Active or SubscriptionStatus.PastDue or SubscriptionStatus.Trialing)
            || periodEnd < CurrentPeriodEndUtc || periodEnd <= nowUtc
            || CancelAtPeriodEnd && periodEnd > CurrentPeriodEndUtc) return false;

        if (periodEnd > CurrentPeriodEndUtc) CurrentPeriodStartUtc = CurrentPeriodEndUtc;
        CurrentPeriodEndUtc = periodEnd;
        Status = SubscriptionStatus.Active;
        GracePeriodEndUtc = null;
        GraceExpiredAtUtc = null;
        UpdatedAtUtc = nowUtc;
        return true;
    }

    public void MarkPastDue(DateTimeOffset graceEndUtc, DateTimeOffset nowUtc)
    {
        if (Status == SubscriptionStatus.PastDue) return;
        Status = SubscriptionStatus.PastDue;
        GracePeriodEndUtc = graceEndUtc;
        UpdatedAtUtc = nowUtc;
    }

    public bool ExpireGrace(DateTimeOffset now)
    {
        if (Status != SubscriptionStatus.PastDue || GraceExpiredAtUtc.HasValue ||
            GracePeriodEndUtc is not { } end || end > now) return false;
        GraceExpiredAtUtc = now;
        UpdatedAtUtc = now;
        return true;
    }

    public void RequestCancellationForDeletion(Guid requestId, DateTimeOffset now)
    {
        if (Status == SubscriptionStatus.Canceled || CancellationRequestId is not null) return;
        CancellationRequestId = requestId;
        NextCancellationAttemptUtc = Status == SubscriptionStatus.Incomplete ? null : now;
        UpdatedAtUtc = now;
    }

    public void ScheduleCancellationRetry(DateTimeOffset now)
    {
        CancellationAttempts++;
        NextCancellationAttemptUtc = CancellationAttempts < BillingLimits.MaxCancellationAttempts
            ? now.AddMinutes(1 << (CancellationAttempts - 1)) : null;
    }

    public void ScheduleCancelAtPeriodEnd(DateTimeOffset nowUtc)
    {
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void CancelImmediately(DateTimeOffset nowUtc)
    {
        NextCancellationAttemptUtc = null;
        Status = SubscriptionStatus.Canceled;
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkRefunded(DateTimeOffset nowUtc)
    {
        Status = SubscriptionStatus.Refunded;
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}
