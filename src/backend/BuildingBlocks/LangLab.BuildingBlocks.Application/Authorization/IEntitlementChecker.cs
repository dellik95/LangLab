namespace LangLab.BuildingBlocks.Application.Authorization;

public sealed record UserEntitlementSnapshot(
    Guid UserId,
    string PlanCode,
    string PlanName,
    IReadOnlyDictionary<string, bool> Entitlements);

public sealed record EntitlementCheckResult(
    bool IsAllowed,
    string CurrentPlanCode,
    string CurrentPlanName,
    string RequiredEntitlement,
    string RequiredPlan);

/// <summary>
/// Server-side plan entitlement checker (#50, #101).
/// Prevents direct API calls to paid features (AI tools, SRS flashcards, mistakes review, etc.) without an eligible plan.
/// </summary>
public interface IEntitlementChecker
{
    Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default);
    void InvalidateCache(Guid userId);
}
