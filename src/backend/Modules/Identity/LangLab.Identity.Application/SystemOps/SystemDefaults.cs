using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.SystemOps;

public static class SystemDefaults
{
    public const string MaskedSecretValue = "********";

    internal const string Google = "google";
    internal const string Apple = "apple";
    internal const string Microsoft = "microsoft";
    internal const string GoogleEnabled = $"oidc.{Google}.enabled";
    internal const string AppleEnabled = $"oidc.{Apple}.enabled";
    internal const string MicrosoftEnabled = $"oidc.{Microsoft}.enabled";
    private const string LegacyDailyTokenBudget = "ai.daily_token_budget.default";
    private const string LegacySessionIdleMinutes = "security.session_idle_minutes";
    private const string LegacyWebhookSecret = "billing.webhook_signing_secret";

    internal static bool IsSupportedFlag(string key) =>
        key is GoogleEnabled or AppleEnabled or MicrosoftEnabled;

    internal static bool IsLegacySetting(string key) =>
        key.Trim().ToLowerInvariant() is LegacyDailyTokenBudget or LegacySessionIdleMinutes or LegacyWebhookSecret;

    internal static SystemSettingDto ToDto(SystemSetting s) =>
        new(s.Key, s.Category, s.IsSecret ? MaskedSecretValue : s.TypedValue, s.IsSecret, s.Version, s.UpdatedAtUtc);

    internal static FeatureFlagDto ToFlagDto(FeatureFlag f) =>
        new(f.Key, f.Scope, f.TargetLanguage, f.Enabled, f.Description, f.Version, f.UpdatedAtUtc);
}
