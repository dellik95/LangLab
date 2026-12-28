using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.BuildingBlocks.Application.FeatureAccess;

/// <summary>
/// Extensible access rule evaluated in deterministic order by <see cref="IFeatureAccessPipeline"/>.
/// Register additional implementations in DI to enforce new cross-cutting policies (e.g. feature flags, rate limits).
/// </summary>
public interface IFeatureAccessRule
{
    int Order { get; }

    Task<FeatureAccessDecision> EvaluateAsync(
        FeatureAccessContext context,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Module-owned quota checker plugged into <see cref="QuotaBudgetRule"/> without cross-module coupling.
/// </summary>
public interface IQuotaResourceChecker
{
    string ResourceKey { get; }

    Task<QuotaCheckResult> CheckAsync(
        Guid userId,
        string? scope,
        long estimatedUnits,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Unified service- and endpoint-layer pipeline enforcing subscription entitlements and metered quotas.
/// </summary>
public interface IFeatureAccessPipeline
{
    Task<FeatureAccessDecision> EvaluateAsync(
        FeatureAccessContext context,
        CancellationToken cancellationToken = default);

    Task<Outcome<T>> ExecuteAsync<T>(
        FeatureAccessContext context,
        Func<CancellationToken, Task<Outcome<T>>> next,
        CancellationToken cancellationToken = default)
        where T : notnull;
}
