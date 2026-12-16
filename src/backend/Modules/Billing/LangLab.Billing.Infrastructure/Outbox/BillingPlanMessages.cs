using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;

namespace LangLab.Billing.Infrastructure.Outbox;

internal static class BillingPlanMessages
{
    internal const string Type = "billing.plan-changed.v1";
    internal const string NextAttempt = "NextAttemptUtc";
    internal const string Review = "RequiresReview";

    internal static OutboxMessage Create(BillingPlanUpdate change, DateTimeOffset now) => new()
    {
        Id = change.MessageId,
        Type = Type,
        OccurredAtUtc = now,
        DedupeKey = $"{Type}:{change.UserId:N}:{change.Revision}",
        PayloadJson = JsonSerializer.Serialize(change)
    };
}
