using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingWebhookEvent : Entity<Guid>
{
    public const string PendingReconciliation = "PendingReconciliation";
    public const string PendingPlanSync = "PendingPlanSync";
    public const string Processed = "Processed";

    private const int MaxAttempts = 16;
    private const int MaxBackoffExponent = 10;
    private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);

    public int ReconciliationAttempts { get; private set; }
    public DateTimeOffset? NextReconciliationAtUtc { get; private set; }
    public bool RequiresReview { get; private set; }
    public string? SignedObjectHash { get; private set; }
    public string Provider { get; private set; } = BillingProviders.Stripe;
    public string ExternalEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string PayloadHash { get; private set; } = string.Empty;
    public string Status { get; private set; } = PendingReconciliation;
    public Guid? PendingPlanSubscriptionId { get; private set; }
    public DateTimeOffset ProcessedAtUtc { get; private set; }

    private BillingWebhookEvent() { }

    public static BillingWebhookEvent Create(
        string provider,
        string externalEventId,
        string eventType,
        string payloadHash,
        DateTimeOffset processedAtUtc,
        string? signedObjectHash = null) => new()
    {
        Id = Guid.CreateVersion7(),
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalEventId = externalEventId.Trim(),
        EventType = eventType.Trim(),
        PayloadHash = payloadHash.Trim(),
        SignedObjectHash = signedObjectHash,
        NextReconciliationAtUtc = processedAtUtc + InitialDelay,
        ProcessedAtUtc = processedAtUtc
    };

    public bool TryScheduleReconciliation(DateTimeOffset now)
    {
        if (Status != PendingReconciliation || RequiresReview || NextReconciliationAtUtc > now)
            return false;

        // Persist the next deadline before I/O so another replica can recover a crashed attempt.
        ReconciliationAttempts++;
        if (ReconciliationAttempts >= MaxAttempts) FlagForReview();
        else NextReconciliationAtUtc = now + InitialDelay * (1 << Math.Min(ReconciliationAttempts, MaxBackoffExponent));
        return true;
    }

    public void FlagForReview()
    {
        if (Status != PendingReconciliation) return;
        NextReconciliationAtUtc = null;
        RequiresReview = true;
    }

    private void ClearSchedule()
    {
        RequiresReview = false;
        NextReconciliationAtUtc = null;
    }

    public void AwaitPlanSync(Guid subscriptionId)
    {
        ClearSchedule();
        PendingPlanSubscriptionId = subscriptionId;
        Status = PendingPlanSync;
    }

    public void RequireReconciliation()
    {
        PendingPlanSubscriptionId = null;
        Status = PendingReconciliation;
    }

    public void MarkProcessed(DateTimeOffset nowUtc)
    {
        PendingPlanSubscriptionId = null;
        ClearSchedule();
        Status = Processed;
        ProcessedAtUtc = nowUtc;
    }
}
