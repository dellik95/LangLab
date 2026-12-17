using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts.Authorization;

namespace LangLab.Ai.Application.Gateway;

internal static class AgentTokenLimit
{
    internal static async Task<int> ResolveAsync(IAiGatewayOptions options, IEntitlementChecker entitlements,
        Guid userId, string agentKey, CancellationToken ct)
    {
        // Placement is part of onboarding, including Free. Paid agents share the plan tier.
        if (string.Equals(agentKey, AiAgentKeys.PlacementAssessor, StringComparison.OrdinalIgnoreCase))
            return options.DefaultMonthlyTokenLimit;

        var access = await entitlements.CheckAsync(userId, EntitlementKeys.AiTutor, ct);
        if (!access.IsAllowed) return 0;

        // Administrators with no subscription retain access to agent evaluation.
        var plan = access.CurrentPlanCode == PlanCodes.Free ? PlanCodes.Pro : access.CurrentPlanCode;
        return options.MonthlyTokensPerAgent(plan);
    }
}
