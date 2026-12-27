namespace LangLab.BuildingBlocks.Application.Abstractions;

public sealed record UserEntitlementSnapshot(
    Guid UserId,
    string PlanCode,
    string PlanName,
    IReadOnlyDictionary<string, bool> Entitlements)
{
    public bool HasEntitlement(string featureKey) =>
        Entitlements.TryGetValue(featureKey, out var allowed) && allowed;
}

public sealed record EntitlementCheckResult(
    bool IsAllowed,
    string CurrentPlanCode,
    string CurrentPlanName,
    string RequiredEntitlement,
    string RequiredPlan);

/// <summary>
/// Server-side plan entitlement checker (#50, #101).
/// Cross-cutting authorization abstraction implemented by the Identity module.
/// </summary>
public interface IEntitlementChecker
{
    Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default);
    Task InvalidateCacheAsync(Guid userId);
}
