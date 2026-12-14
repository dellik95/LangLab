using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingWebhookEvent : Entity<Guid>
{
    public const string PendingReconciliation = "PendingReconciliation";
    public const string PendingPlanSync = "PendingPlanSync";
    public const string Processed = "Processed";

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
        DateTimeOffset processedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalEventId = externalEventId.Trim(),
        EventType = eventType.Trim(),
        PayloadHash = payloadHash.Trim(),
        ProcessedAtUtc = processedAtUtc
    };

    public void AwaitPlanSync(Guid subscriptionId)
    {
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
        Status = Processed;
        ProcessedAtUtc = nowUtc;
    }
}
