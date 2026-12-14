using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingWebhookEvent : Entity<Guid>
{
    public string Provider { get; private set; } = "stripe";
    public string ExternalEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string PayloadHash { get; private set; } = string.Empty;
    public string Status { get; private set; } = "Processed";
    public DateTimeOffset ProcessedAtUtc { get; private set; }

    private BillingWebhookEvent() { }

    public static BillingWebhookEvent Create(
        string provider,
        string externalEventId,
        string eventType,
        string payloadHash,
        string status,
        DateTimeOffset processedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalEventId = externalEventId.Trim(),
        EventType = eventType.Trim(),
        PayloadHash = payloadHash.Trim(),
        Status = status.Trim(),
        ProcessedAtUtc = processedAtUtc
    };
}
