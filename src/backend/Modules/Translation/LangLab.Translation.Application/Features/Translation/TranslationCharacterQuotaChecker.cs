using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class TranslationCharacterQuotaChecker(
    LangLab.Billing.Contracts.TranslationLimits limits,
    ITranslationUsageReader usageReader,
    IEntitlementChecker entitlements,
    IClock clock) : IQuotaResourceChecker
{
    private const int MinimumRetrySeconds = 1;

    public string ResourceKey => QuotaResourceKeys.TranslationCharacters;

    public async Task<QuotaCheckResult> CheckAsync(
        Guid userId,
        string? scope,
        long estimatedUnits,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow.ToUniversalTime();
        var monthStart = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var nextMonth = monthStart.AddMonths(1);
        var retryAfter = Math.Max(MinimumRetrySeconds, (int)Math.Ceiling((nextMonth - nowUtc).TotalSeconds));

        var snapshot = await entitlements.GetUserEntitlementsAsync(userId, cancellationToken);
        var effectivePlan = string.Equals(snapshot.PlanCode, PlanCodes.Free, StringComparison.OrdinalIgnoreCase)
            && snapshot.HasEntitlement(EntitlementKeys.AiTranslator)
            ? PlanCodes.Pro
            : snapshot.PlanCode;
        var limit = limits.ForPlan(effectivePlan);
        var used = await usageReader.GetUserMonthlyCharactersAsync(userId, monthStart, cancellationToken);
        var remaining = Math.Max(0L, limit - used);

        if (limit <= 0 || remaining < estimatedUnits)
        {
            return QuotaCheckResult.Deny(
                ResourceKey,
                scope,
                snapshot.PlanCode,
                limit,
                used,
                remaining,
                retryAfter,
                TranslationErrorCodes.TranslationQuotaExceeded,
                "Monthly cloud translation allowance has been exhausted.");
        }

        return QuotaCheckResult.Allow(
            ResourceKey,
            scope,
            snapshot.PlanCode,
            limit,
            used,
            remaining);
    }
}
