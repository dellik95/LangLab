using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Translation;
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
    IEntitlementChecker entitlements,
    TranslationLimits? translationLimits = null,
    ITranslationUsageReader? translationUsage = null)
{
    public async Task<AiQuotaSummaryDto> HandleAsync(
        Guid userId,
        string agentKey = AiAgentKeys.Translator,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow.ToUniversalTime();
        var periodKey = nowUtc.UtcDateTime.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var monthStart = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var resetsAt = monthStart.AddMonths(1);
        var key = agentKey.Trim().ToLowerInvariant();
        var limit = await AgentTokenLimit.ResolveAsync(limits, entitlements, userId, key, cancellationToken);
        var quota = await repository.ReadQuotaAsync(userId, key, periodKey, cancellationToken);

        var charLimit = 0;
        var usedChars = 0L;
        if (translationLimits is not null)
        {
            var access = await entitlements.GetUserEntitlementsAsync(userId, cancellationToken);
            charLimit = translationLimits.ForPlan(access.PlanCode);
            usedChars = translationUsage is not null
                ? await translationUsage.GetUserMonthlyCharactersAsync(userId, monthStart, cancellationToken)
                : 0L;
        }
        var remainingChars = Math.Max(0L, charLimit - usedChars);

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
            options.EnforceEuResidency,
            charLimit,
            usedChars,
            remainingChars,
            resetsAt);
    }
}
