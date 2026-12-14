using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class Subscription : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string PlanCode { get; private set; } = "free";
    public BillingCycle BillingCycle { get; private set; } = BillingCycle.Monthly;
    public SubscriptionStatus Status { get; private set; } = SubscriptionStatus.Incomplete;
    public string Provider { get; private set; } = "dev";
    public string ExternalSubscriptionId { get; private set; } = string.Empty;
    public string? CheckoutSessionId { get; private set; }
    public DateTimeOffset CurrentPeriodStartUtc { get; private set; }
    public DateTimeOffset CurrentPeriodEndUtc { get; private set; }
    public DateTimeOffset? GracePeriodEndUtc { get; private set; }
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
        string checkoutSessionId,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        PlanCode = planCode.Trim().ToLowerInvariant(),
        BillingCycle = cycle,
        Status = SubscriptionStatus.Incomplete,
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalSubscriptionId = $"sub_pending_{Guid.NewGuid():N}"[..28],
        CheckoutSessionId = checkoutSessionId,
        CurrentPeriodStartUtc = nowUtc,
        CurrentPeriodEndUtc = cycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1),
        CancelAtPeriodEnd = false,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc
    };

    public void Activate(string externalSubscriptionId, DateTimeOffset periodStartUtc, DateTimeOffset periodEndUtc, DateTimeOffset nowUtc)
    {
        ExternalSubscriptionId = string.IsNullOrWhiteSpace(externalSubscriptionId) ? ExternalSubscriptionId : externalSubscriptionId.Trim();
        Status = SubscriptionStatus.Active;
        CurrentPeriodStartUtc = periodStartUtc;
        CurrentPeriodEndUtc = periodEndUtc;
        GracePeriodEndUtc = null;
        CancelAtPeriodEnd = false;
        CanceledAtUtc = null;
        UpdatedAtUtc = nowUtc;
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
        UpdatedAtUtc = nowUtc;
        return true;
    }

    public void MarkPastDue(DateTimeOffset graceEndUtc, DateTimeOffset nowUtc)
    {
        Status = SubscriptionStatus.PastDue;
        GracePeriodEndUtc = graceEndUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void ScheduleCancelAtPeriodEnd(DateTimeOffset nowUtc)
    {
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void Resume(DateTimeOffset nowUtc)
    {
        CancelAtPeriodEnd = false;
        CanceledAtUtc = null;
        if (Status == SubscriptionStatus.Canceled && CurrentPeriodEndUtc > nowUtc)
        {
            Status = SubscriptionStatus.Active;
        }
        UpdatedAtUtc = nowUtc;
    }

    public void CancelImmediately(DateTimeOffset nowUtc)
    {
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
