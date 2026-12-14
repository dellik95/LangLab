using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.SystemOps;

public static class SystemDefaults
{
    public const string MaskedSecretValue = "********";

    internal static bool IsSupportedFlag(string key) =>
        key is "oidc.google.enabled" or "oidc.apple.enabled" or "oidc.microsoft.enabled";

    internal static bool IsLegacySetting(string key) =>
        key.Trim().ToLowerInvariant() is "ai.daily_token_budget.default" or "security.session_idle_minutes"
            or "billing.webhook_signing_secret";

    internal static SystemSettingDto ToDto(SystemSetting s) =>
        new(s.Key, s.Category, s.IsSecret ? MaskedSecretValue : s.TypedValue, s.IsSecret, s.Version, s.UpdatedAtUtc);

    internal static FeatureFlagDto ToFlagDto(FeatureFlag f) =>
        new(f.Key, f.Scope, f.TargetLanguage, f.Enabled, f.Description, f.Version, f.UpdatedAtUtc);
}
