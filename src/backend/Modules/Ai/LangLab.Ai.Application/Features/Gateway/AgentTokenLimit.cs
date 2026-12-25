using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Features.Gateway;

internal static class AgentTokenLimit
{
    internal static async Task<int> ResolveAsync(PlanTokenLimits limits, IEntitlementChecker entitlements,
        Guid userId, string agentKey, CancellationToken ct)
    {
        // Placement is part of onboarding, including Free. Paid agents share the plan tier.
        if (string.Equals(agentKey, AiAgentKeys.PlacementAssessor, StringComparison.OrdinalIgnoreCase))
            return limits.Pro;

        var access = await entitlements.CheckAsync(userId, EntitlementKeys.AiTutor, ct);
        if (!access.IsAllowed) return 0;

        // Administrators with no subscription retain access to agent evaluation.
        var plan = access.CurrentPlanCode == PlanCodes.Free ? PlanCodes.Pro : access.CurrentPlanCode;
        return limits.MonthlyTokensPerAgent(plan);
    }
}
