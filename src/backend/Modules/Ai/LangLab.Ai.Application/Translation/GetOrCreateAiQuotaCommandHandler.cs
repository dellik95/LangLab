using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Translation;

public sealed class GetOrCreateAiQuotaCommandHandler(
    IAiRepository repository,
    IAiGatewayOptions options,
    IClock clock)
{
    public async Task<AiQuotaSummaryDto> HandleAsync(
        Guid userId,
        string agentKey = AiAgentKeys.Translator,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var periodKey = nowUtc.ToString("yyyy-MM");
        var quota = await repository.GetOrCreateQuotaAsync(
            userId,
            agentKey,
            periodKey,
            options.DefaultMonthlyTokenLimit,
            options.DefaultMonthlySpendCapUsd,
            nowUtc,
            cancellationToken);

        return new AiQuotaSummaryDto(
            quota.AgentKey,
            quota.PeriodKey,
            quota.MonthlyTokenLimit,
            quota.UsedTokens,
            quota.ReservedTokens,
            quota.RemainingTokens,
            quota.MonthlySpendCapUsd,
            quota.SpentUsd,
            options.Provider,
            options.Region,
            options.EnforceEuResidency);
    }
}
