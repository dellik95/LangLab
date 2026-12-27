using System.Globalization;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed class AiTokenQuotaChecker(
    PlanTokenLimits limits,
    IAiRepository repository,
    IClock clock,
    IEntitlementChecker entitlements) : IQuotaResourceChecker
{
    private const string PeriodFormat = "yyyy-MM";
    private const int MinimumRetrySeconds = 1;

    public string ResourceKey => QuotaResourceKeys.AiTokens;

    public async Task<QuotaCheckResult> CheckAsync(
        Guid userId,
        string? scope,
        long estimatedUnits,
        CancellationToken cancellationToken = default)
    {
        var agentKey = string.IsNullOrWhiteSpace(scope)
            ? AiAgentKeys.Tutor
            : scope.Trim().ToLowerInvariant();

        var nowUtc = clock.UtcNow.ToUniversalTime();
        var periodKey = nowUtc.UtcDateTime.ToString(PeriodFormat, CultureInfo.InvariantCulture);
        var monthStart = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var nextMonth = monthStart.AddMonths(1);
        var retryAfterMonth = Math.Max(MinimumRetrySeconds, (int)Math.Ceiling((nextMonth - nowUtc).TotalSeconds));

        var snapshot = await entitlements.GetUserEntitlementsAsync(userId, cancellationToken);
        var tokenLimit = await AgentTokenLimit.ResolveAsync(limits, entitlements, userId, agentKey, cancellationToken);
        var quota = await repository.ReadQuotaAsync(userId, agentKey, periodKey, cancellationToken);

        var used = quota is null ? 0L : (long)quota.UsedTokens + quota.ReservedTokens;
        var remaining = quota?.RemainingFor(tokenLimit) ?? tokenLimit;

        if (tokenLimit <= 0 || remaining < estimatedUnits)
        {
            return QuotaCheckResult.Deny(
                ResourceKey,
                agentKey,
                snapshot.PlanCode,
                tokenLimit,
                used,
                Math.Max(0L, remaining),
                retryAfterMonth,
                AiErrorCodes.QuotaExceeded,
                "Monthly AI token allowance for this assistant has been exhausted.");
        }

        if (quota is not null && quota.RemainingSpendUsd <= 0m)
        {
            return QuotaCheckResult.Deny(
                ResourceKey,
                agentKey,
                snapshot.PlanCode,
                tokenLimit,
                used,
                0L,
                AiLimits.SpendCapRetrySeconds,
                AiErrorCodes.MonthlySpendCapExceeded,
                "Monthly AI spend cap has been reached.");
        }

        return QuotaCheckResult.Allow(
            ResourceKey,
            agentKey,
            snapshot.PlanCode,
            tokenLimit,
            used,
            remaining);
    }
}
