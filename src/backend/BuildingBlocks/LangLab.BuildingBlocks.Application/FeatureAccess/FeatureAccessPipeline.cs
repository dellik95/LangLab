using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.BuildingBlocks.Application.FeatureAccess;

public sealed class FeatureAccessPipeline(IEnumerable<IFeatureAccessRule> rules) : IFeatureAccessPipeline
{
    private readonly IFeatureAccessRule[] _orderedRules = rules.OrderBy(r => r.Order).ToArray();

    public async Task<FeatureAccessDecision> EvaluateAsync(
        FeatureAccessContext context,
        CancellationToken cancellationToken = default)
    {
        foreach (var rule in _orderedRules)
        {
            var decision = await rule.EvaluateAsync(context, cancellationToken);
            if (!decision.IsAllowed)
            {
                return decision;
            }
        }

        return FeatureAccessDecision.Allow();
    }

    public async Task<Outcome<T>> ExecuteAsync<T>(
        FeatureAccessContext context,
        Func<CancellationToken, Task<Outcome<T>>> next,
        CancellationToken cancellationToken = default)
        where T : notnull
    {
        var decision = await EvaluateAsync(context, cancellationToken);
        if (!decision.IsAllowed && decision.Denial is not null)
        {
            return decision.Denial.ToDomainFailure();
        }

        return await next(cancellationToken);
    }

    /// <summary>
    /// Creates a minimal entitlement-only pipeline for isolated unit tests without full DI registration.
    /// </summary>
    public static IFeatureAccessPipeline FromEntitlementChecker(IEntitlementChecker entitlementChecker) =>
        new FeatureAccessPipeline([new SubscriptionEntitlementRule(entitlementChecker)]);
}

public sealed class SubscriptionEntitlementRule(IEntitlementChecker entitlements) : IFeatureAccessRule
{
    public int Order => FeatureAccessRuleOrder.SubscriptionEntitlement;

    public async Task<FeatureAccessDecision> EvaluateAsync(
        FeatureAccessContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(context.RequiredFeature))
        {
            return FeatureAccessDecision.Allow();
        }

        var check = await entitlements.CheckAsync(context.UserId, context.RequiredFeature, cancellationToken);
        return check.IsAllowed
            ? FeatureAccessDecision.Allow()
            : FeatureAccessDecision.DeniedByEntitlement(
                check.CurrentPlanCode,
                check.RequiredEntitlement,
                check.RequiredPlan);
    }
}

public sealed class QuotaBudgetRule(IEnumerable<IQuotaResourceChecker> checkers) : IFeatureAccessRule
{
    private readonly Dictionary<string, IQuotaResourceChecker> _checkersByKey =
        checkers.ToDictionary(c => c.ResourceKey, StringComparer.OrdinalIgnoreCase);

    public int Order => FeatureAccessRuleOrder.QuotaBudget;

    public async Task<FeatureAccessDecision> EvaluateAsync(
        FeatureAccessContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(context.QuotaResource))
        {
            return FeatureAccessDecision.Allow();
        }

        if (!_checkersByKey.TryGetValue(context.QuotaResource, out var checker))
        {
            return FeatureAccessDecision.Allow();
        }

        var result = await checker.CheckAsync(
            context.UserId,
            context.QuotaScope,
            Math.Max(1L, context.EstimatedUnits),
            cancellationToken);

        return result.IsAllowed
            ? FeatureAccessDecision.Allow()
            : FeatureAccessDecision.DeniedByQuota(result);
    }
}
