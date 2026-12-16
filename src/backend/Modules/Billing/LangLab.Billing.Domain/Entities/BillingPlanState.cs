using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Billing.Domain.Entities;

/// <summary>Optimistic version of a user's complete billing decision across all agreements.</summary>
public sealed class BillingPlanState
{
    private BillingPlanState() { }

    public Guid UserId { get; private set; }
    public long Revision { get; private set; }
    public Guid LatestMessageId { get; private set; }

    public static BillingPlanState ForUser(Guid userId) => new() { UserId = userId };

    public string Advance(Guid messageId, IEnumerable<string> entitledPlans)
    {
        if (messageId == Guid.Empty) throw new ArgumentException("Message ID is required.", nameof(messageId));

        var effective = EffectivePlan(entitledPlans);
        Revision = checked(Revision + 1);
        LatestMessageId = messageId;
        return effective;
    }

    public static string EffectivePlan(IEnumerable<string> entitledPlans)
    {
        // Team includes Premium benefits. No qualifying agreement means the free tier.
        var effective = PlanCodes.Free;
        foreach (var plan in entitledPlans)
        {
            if (!PlanCodes.IsValid(plan)) throw new InvalidOperationException("Unsupported billing plan.");
            var normalized = PlanCodes.Normalize(plan);
            if (normalized == PlanCodes.Team || effective == PlanCodes.Free) effective = normalized;
        }

        return effective;
    }

    public static bool GrantsAccess(SubscriptionStatus status, DateTimeOffset? graceEnd, DateTimeOffset now) =>
        status is SubscriptionStatus.Active or SubscriptionStatus.Trialing
        || status == SubscriptionStatus.PastDue && graceEnd > now;
}
