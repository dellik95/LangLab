using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Identity.Contracts.Authorization;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Gateway;

public sealed class GetAiQuotaQueryHandler(
    PlanTokenLimits limits,
    IAiRepository repository,
    IAiGatewayOptions options,
    IClock clock,
    IEntitlementChecker entitlements)
{
    public async Task<AiQuotaSummaryDto> HandleAsync(
        Guid userId,
        string agentKey = AiAgentKeys.Translator,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var periodKey = nowUtc.UtcDateTime.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var key = agentKey.Trim().ToLowerInvariant();
        var limit = await AgentTokenLimit.ResolveAsync(limits, entitlements, userId, key, cancellationToken);
        var quota = await repository.ReadQuotaAsync(userId, key, periodKey, cancellationToken);
        return new AiQuotaSummaryDto(
            key,
            periodKey,
            limit,
            quota?.UsedTokens ?? 0,
            quota?.ReservedTokens ?? 0,
            quota?.RemainingFor(limit) ?? limit,
            quota?.MonthlySpendCapUsd ?? options.DefaultMonthlySpendCapUsd,
            quota?.SpentUsd ?? 0m,
            options.Provider,
            options.Region,
            options.EnforceEuResidency);
    }
}
