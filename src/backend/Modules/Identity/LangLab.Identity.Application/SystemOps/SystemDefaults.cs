using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.SystemOps;

public sealed class SystemDefaults(
    ISystemOpsRepository repository,
    IClock clock)
{
    public const string MaskedSecretValue = "********";

    internal static readonly SemaphoreSlim SeedLock = new(1, 1);

    internal async Task EnsureDefaultOperationalSeedsAsync(CancellationToken ct)
    {
        await SeedLock.WaitAsync(ct);
        try
        {
            var existingSettings = await repository.ListSettingsAsync(ct);
            var existingFlags = await repository.ListFeatureFlagsAsync(ct);
            var existingJobs = await repository.ListJobRunsAsync(5, ct);
            var now = clock.UtcNow;
            var mutated = false;

            if (existingSettings.Count == 0)
            {
                await repository.AddSettingAsync(SystemSetting.Create("ai.daily_token_budget.default", "AI", "25000", false, now), ct);
                await repository.AddSettingAsync(SystemSetting.Create("security.session_idle_minutes", "Security", "10080", false, now), ct);
                await repository.AddSettingAsync(SystemSetting.Create("billing.webhook_signing_secret", "Billing", "whsec_demo_redacted_value", true, now), ct);
                mutated = true;
            }

            if (existingFlags.Count == 0)
            {
                await repository.AddFeatureFlagAsync(FeatureFlag.Create("oidc.google.enabled", "Global", null, true, "Enable Google OIDC account linking and login", now), ct);
                await repository.AddFeatureFlagAsync(FeatureFlag.Create("oidc.microsoft.enabled", "Global", null, true, "Enable Microsoft OIDC account linking and login", now), ct);
                await repository.AddFeatureFlagAsync(FeatureFlag.Create("oidc.apple.enabled", "Global", null, false, "Enable Sign in with Apple (requires Apple developer key)", now), ct);
                await repository.AddFeatureFlagAsync(FeatureFlag.Create("ai.rag.multi_step_workflows", "Global", "es", true, "Enable 2-step RAG Explain + Practice AI agent workflows", now), ct);
                await repository.AddFeatureFlagAsync(FeatureFlag.Create("offline.pwa_sync.enabled", "Global", null, true, "Enable offline course download manifests and sync", now), ct);
                mutated = true;
            }

            if (existingJobs.Count == 0)
            {
                await repository.AddJobRunAsync(SystemJobRun.Create("IdentityOutboxDispatcher", "outbox:identity:bootstrap", "default", "Succeeded", 1, null, "seed-trace-01", now.AddMinutes(-15), now.AddMinutes(-15).AddSeconds(1)), ct);
                await repository.AddJobRunAsync(SystemJobRun.Create("ReminderDispatchJob", "reminders:2026-12-06:batch-1", "notifications", "Failed", 1, "Transient SMTP timeout on first delivery attempt", "seed-trace-02", now.AddMinutes(-5), now.AddMinutes(-5).AddSeconds(4)), ct);
                mutated = true;
            }

            if (mutated)
            {
                await repository.SaveChangesAsync(ct);
            }
        }
        finally
        {
            SeedLock.Release();
        }
    }

    internal static SystemSettingDto ToDto(SystemSetting s) =>
        new(s.Key, s.Category, s.IsSecret ? MaskedSecretValue : s.TypedValue, s.IsSecret, s.Version, s.UpdatedAtUtc);

    internal static FeatureFlagDto ToFlagDto(FeatureFlag f) =>
        new(f.Key, f.Scope, f.TargetLanguage, f.Enabled, f.Description, f.Version, f.UpdatedAtUtc);
}
