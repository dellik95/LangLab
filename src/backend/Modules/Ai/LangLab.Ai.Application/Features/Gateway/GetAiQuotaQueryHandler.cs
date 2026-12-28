using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Ai.Domain.Constants;
using LangLab.Translation.Contracts;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed class GetAiQuotaQueryHandler(
    PlanTokenLimits limits,
    IAiRepository repository,
    IAiGatewayOptions options,
    IClock clock,
    IEntitlementChecker entitlements,
    TranslationLimits? translationLimits = null,
    ITranslationUsageReader? translationUsage = null,
    IAiAvailabilityChecker? availabilityChecker = null,
    ITranslationOperations? translationOperations = null)
{
    private const string AiTranslationProviderName = "AI";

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
            var effectivePlan = string.Equals(access.PlanCode, PlanCodes.Free, StringComparison.OrdinalIgnoreCase)
                && access.HasEntitlement(EntitlementKeys.AiTranslator)
                ? PlanCodes.Pro
                : access.PlanCode;
            charLimit = translationLimits.ForPlan(effectivePlan);
            usedChars = translationUsage is not null
                ? await translationUsage.GetUserMonthlyCharactersAsync(userId, monthStart, cancellationToken)
                : 0L;
        }
        var remainingChars = Math.Max(0L, charLimit - usedChars);

        var isAvailable = await ResolveAvailabilityAsync(key, cancellationToken);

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
            resetsAt,
            isAvailable);
    }

    private async Task<bool> ResolveAvailabilityAsync(string agentKey, CancellationToken cancellationToken)
    {
        var activeAgent = await repository.GetActiveAgentVersionAsync(agentKey, cancellationToken);
        if (activeAgent is null)
        {
            return false;
        }

        if (availabilityChecker is not null && !await availabilityChecker.IsProviderAvailableAsync(cancellationToken))
        {
            return false;
        }

        if (string.Equals(agentKey, AiAgentKeys.Translator, StringComparison.OrdinalIgnoreCase)
            && translationOperations is not null)
        {
            var statuses = await translationOperations.GetProviderStatusesAsync(cancellationToken);
            var aiProvider = statuses.FirstOrDefault(
                s => string.Equals(s.Name, AiTranslationProviderName, StringComparison.OrdinalIgnoreCase));
            if (aiProvider is not null && (!aiProvider.Enabled || !aiProvider.Configured))
            {
                return false;
            }
        }

        return true;
    }
}
