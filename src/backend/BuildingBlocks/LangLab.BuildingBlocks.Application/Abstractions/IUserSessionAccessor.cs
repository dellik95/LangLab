using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.BuildingBlocks.Application.Abstractions;

/// <summary>
/// Per-request immutable snapshot of the active caller's session context:
/// identity, UI locale, active target language, timezone, billing plan, and resolved feature entitlements.
/// Initialized once per HTTP request by UserSessionMiddleware and consumed anywhere via <see cref="IUserSessionAccessor"/>.
/// </summary>
public sealed record UserSessionContext(
    Guid? UserId,
    string? Email,
    bool IsAuthenticated,
    IReadOnlyCollection<string> Roles,
    string UiLocale,
    string ActiveTargetLanguage,
    string Timezone,
    string PlanCode,
    string PlanName,
    IReadOnlyDictionary<string, bool> Entitlements)
{
    public static readonly UserSessionContext AnonymousDefault = new(
        UserId: null,
        Email: null,
        IsAuthenticated: false,
        Roles: Array.Empty<string>(),
        UiLocale: DefaultLocales.Ukrainian,
        ActiveTargetLanguage: DefaultLocales.Spanish,
        Timezone: "UTC",
        PlanCode: PlanCodes.Free,
        PlanName: PlanCodes.GetDisplayName(PlanCodes.Free),
        Entitlements: PlanEntitlementMatrix.ResolveEntitlements(PlanCodes.Free, isAdministrator: false));

    public bool IsInRole(string role) =>
        Roles.Any(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));

    public bool HasFeature(string entitlementKey) =>
        Entitlements.TryGetValue(entitlementKey, out var granted) && granted;
}

/// <summary>
/// Ambient per-request accessor exposing the resolved <see cref="UserSessionContext"/>
/// without threading locale, plan, or entitlement arguments through handlers and repositories.
/// </summary>
public interface IUserSessionAccessor
{
    UserSessionContext Current { get; }
}

/// <summary>
/// Internal request-pipeline writer used by UserSessionMiddleware to initialize the scoped session snapshot.
/// </summary>
public interface IUserSessionContextInitializer
{
    void Initialize(UserSessionContext context);
}
