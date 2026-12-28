using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.BuildingBlocks.Application.FeatureAccess;

public enum FeatureAccessDenialKind
{
    Unauthenticated,
    EntitlementRequired,
    QuotaExceeded
}

public sealed record FeatureAccessContext(
    Guid UserId,
    string? RequiredFeature = null,
    string? QuotaResource = null,
    string? QuotaScope = null,
    long EstimatedUnits = 1);

public sealed record FeatureAccessDenial(
    FeatureAccessDenialKind Kind,
    string ErrorCode,
    string Message,
    string? CurrentPlanCode = null,
    string? RequiredFeature = null,
    string? RequiredPlan = null,
    string? QuotaResource = null,
    string? QuotaScope = null,
    long? QuotaLimit = null,
    long? QuotaUsed = null,
    long? QuotaRemaining = null,
    int? RetryAfterSeconds = null)
{
    private const int DefaultRetryAfterSeconds = 60;

    public DomainFailure ToDomainFailure() => Kind switch
    {
        FeatureAccessDenialKind.QuotaExceeded => new TooManyRequestsFailure(ErrorCode, Message, RetryAfterSeconds ?? DefaultRetryAfterSeconds),
        _ => new ForbiddenFailure(ErrorCode, Message)
    };
}

public sealed record FeatureAccessDecision(bool IsAllowed, FeatureAccessDenial? Denial = null)
{
    public static FeatureAccessDecision Allow() => new(true);

    public static FeatureAccessDecision Deny(FeatureAccessDenial denial) => new(false, denial);

    public static FeatureAccessDecision DeniedByEntitlement(
        string currentPlanCode,
        string requiredFeature,
        string requiredPlan) =>
        new(
            false,
            new FeatureAccessDenial(
                Kind: FeatureAccessDenialKind.EntitlementRequired,
                ErrorCode: EntitlementKeys.EntitlementRequiredErrorCode,
                Message: $"This feature requires the {requiredPlan} plan.",
                CurrentPlanCode: currentPlanCode,
                RequiredFeature: requiredFeature,
                RequiredPlan: requiredPlan));

    public static FeatureAccessDecision DeniedByQuota(QuotaCheckResult quota) =>
        new(
            false,
            new FeatureAccessDenial(
                Kind: FeatureAccessDenialKind.QuotaExceeded,
                ErrorCode: quota.ErrorCode ?? QuotaErrorCodes.QuotaExceeded,
                Message: quota.Reason ?? "Monthly usage quota has been reached.",
                CurrentPlanCode: quota.PlanCode,
                QuotaResource: quota.ResourceKey,
                QuotaScope: quota.Scope,
                QuotaLimit: quota.Limit,
                QuotaUsed: quota.Used,
                QuotaRemaining: quota.Remaining,
                RetryAfterSeconds: quota.RetryAfterSeconds));
}

public sealed record QuotaCheckResult(
    bool IsAllowed,
    string ResourceKey,
    string? Scope,
    string PlanCode,
    long Limit,
    long Used,
    long Remaining,
    int? RetryAfterSeconds = null,
    string? ErrorCode = null,
    string? Reason = null)
{
    public static QuotaCheckResult Allow(
        string resourceKey,
        string? scope,
        string planCode,
        long limit,
        long used,
        long remaining) =>
        new(true, resourceKey, scope, planCode, limit, used, remaining);

    public static QuotaCheckResult Deny(
        string resourceKey,
        string? scope,
        string planCode,
        long limit,
        long used,
        long remaining,
        int retryAfterSeconds,
        string errorCode,
        string reason) =>
        new(false, resourceKey, scope, planCode, limit, used, remaining, retryAfterSeconds, errorCode, reason);
}
