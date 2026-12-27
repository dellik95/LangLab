namespace LangLab.BuildingBlocks.Domain.Constants;

public static class QuotaResourceKeys
{
    public const string AiTokens = "ai.tokens";
    public const string TranslationCharacters = "translation.characters";
}

public static class QuotaErrorCodes
{
    public const string QuotaExceeded = "QUOTA_EXCEEDED";
}

public static class FeatureAccessRuleOrder
{
    public const int SubscriptionEntitlement = 100;
    public const int QuotaBudget = 200;
}

public static class FeatureAccessProblemDetails
{
    public const string EntitlementRequiredType = "https://langlab.eu/errors/entitlement-required";
    public const string EntitlementRequiredTitle = "Plan upgrade required";
    public const string QuotaExceededType = "https://langlab.eu/errors/quota-exceeded";
    public const string QuotaExceededTitle = "Monthly quota exceeded";

    public const string RequiredEntitlementExtension = "requiredEntitlement";
    public const string RequiredPlanExtension = "requiredPlan";
    public const string CurrentPlanExtension = "currentPlan";
    public const string QuotaResourceExtension = "quotaResource";
    public const string QuotaScopeExtension = "quotaScope";
    public const string QuotaLimitExtension = "quotaLimit";
    public const string QuotaUsedExtension = "quotaUsed";
    public const string QuotaRemainingExtension = "quotaRemaining";
    public const string RetryAfterSecondsExtension = "retryAfterSeconds";
}

public static class HttpCacheHeaders
{
    public const string PrivateNoStore = "private, no-store";
}
