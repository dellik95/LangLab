using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.SystemOps;

public sealed record SystemSettingDto(
    string Key,
    string Category,
    string DisplayValue,
    bool IsSecret,
    int Version,
    DateTimeOffset UpdatedAtUtc);

public sealed record UpdateSystemSettingRequest(
    string Value,
    int ExpectedVersion,
    string? Category = null,
    bool? IsSecret = null);

public sealed record FeatureFlagDto(
    string Key,
    string Scope,
    string? TargetLanguage,
    bool Enabled,
    string Description,
    int Version,
    DateTimeOffset UpdatedAtUtc);

public sealed record UpdateFeatureFlagRequest(
    bool Enabled,
    int ExpectedVersion,
    string? Description = null);

public sealed record SystemJobRunDto(
    Guid Id,
    string JobType,
    string BusinessKey,
    string Queue,
    string Status,
    int Attempt,
    string? ErrorMessage,
    string TraceId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public sealed record RetryJobResultDto(
    Guid JobId,
    string BusinessKey,
    string Status,
    int Attempt,
    bool WasIdempotentNoOp);

public interface ISystemOpsRepository
{
    Task<IReadOnlyList<SystemSetting>> ListSettingsAsync(CancellationToken ct);
    Task<SystemSetting?> FindSettingAsync(string key, CancellationToken ct);
    Task AddSettingAsync(SystemSetting setting, CancellationToken ct);
    Task<IReadOnlyList<FeatureFlag>> ListFeatureFlagsAsync(CancellationToken ct);
    Task<FeatureFlag?> FindFeatureFlagAsync(string key, CancellationToken ct);
    Task AddFeatureFlagAsync(FeatureFlag flag, CancellationToken ct);
    Task<IReadOnlyList<SystemJobRun>> ListJobRunsAsync(int limit, CancellationToken ct);
    Task<SystemJobRun?> FindJobRunAsync(Guid id, CancellationToken ct);
    Task<bool> HasSucceededJobForBusinessKeyAsync(string businessKey, CancellationToken ct);
    Task AddJobRunAsync(SystemJobRun run, CancellationToken ct);
    Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}

public sealed class SystemOpsHandler(ISystemOpsRepository repository, IClock clock)
{
    public const string MaskedSecretValue = "********";
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    public async Task<IReadOnlyList<SystemSettingDto>> ListSettingsAsync(CancellationToken ct = default)
    {
        await EnsureDefaultOperationalSeedsAsync(ct);
        var items = await repository.ListSettingsAsync(ct);
        return items.Select(ToDto).ToList();
    }

    public async Task<Outcome<SystemSettingDto>> UpdateSettingAsync(
        string key,
        UpdateSystemSettingRequest request,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return (DomainFailure)ValidationFailure.ForField("key", "Setting key is required.");
        }

        await EnsureDefaultOperationalSeedsAsync(ct);
        var now = clock.UtcNow;
        var existing = await repository.FindSettingAsync(key.Trim(), ct);
        if (existing is null)
        {
            var created = SystemSetting.Create(key.Trim(), request.Category ?? "General", request.Value ?? string.Empty, request.IsSecret ?? false, now, actorId);
            await repository.AddSettingAsync(created, ct);
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, null, AuditAction.SystemSettingChanged, null, SerializeAuditValue(created.Key, created.IsSecret ? MaskedSecretValue : created.TypedValue, created.Version), traceId, now),
                ct);
            await repository.SaveChangesAsync(ct);
            return ToDto(created);
        }

        if (existing.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                "SETTING_VERSION_CONFLICT",
                $"Setting '{existing.Key}' was modified by another admin (expected v{request.ExpectedVersion}, actual v{existing.Version}). Reload and retry.");
        }

        var oldSafe = existing.IsSecret ? MaskedSecretValue : existing.TypedValue;
        var oldVersion = existing.Version;
        existing.UpdateValue(request.Value ?? string.Empty, actorId, now);
        var newSafe = existing.IsSecret ? MaskedSecretValue : existing.TypedValue;

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                null,
                AuditAction.SystemSettingChanged,
                SerializeAuditValue(existing.Key, oldSafe, oldVersion),
                SerializeAuditValue(existing.Key, newSafe, existing.Version),
                traceId,
                now),
            ct);
        await repository.SaveChangesAsync(ct);
        return ToDto(existing);
    }

    public async Task<IReadOnlyList<FeatureFlagDto>> ListFeatureFlagsAsync(CancellationToken ct = default)
    {
        await EnsureDefaultOperationalSeedsAsync(ct);
        var flags = await repository.ListFeatureFlagsAsync(ct);
        return flags.Select(ToFlagDto).ToList();
    }

    public async Task<Outcome<FeatureFlagDto>> UpdateFeatureFlagAsync(
        string key,
        UpdateFeatureFlagRequest request,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        await EnsureDefaultOperationalSeedsAsync(ct);
        var flag = await repository.FindFeatureFlagAsync(key.Trim(), ct);
        if (flag is null)
        {
            return (DomainFailure)new NotFoundFailure("FeatureFlag", key);
        }

        if (flag.Version != request.ExpectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                "FLAG_VERSION_CONFLICT",
                $"Feature flag '{flag.Key}' version mismatch (expected v{request.ExpectedVersion}, actual v{flag.Version}).");
        }

        var now = clock.UtcNow;
        var oldJson = JsonSerializer.Serialize(new { flag.Key, flag.Enabled, flag.Version });
        flag.Toggle(request.Enabled, request.Description, actorId, now);
        var newJson = JsonSerializer.Serialize(new { flag.Key, flag.Enabled, flag.Version });

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actorId, null, AuditAction.FeatureFlagChanged, oldJson, newJson, traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);
        return ToFlagDto(flag);
    }

    public async Task<IReadOnlyList<SystemJobRunDto>> ListJobsAsync(int limit = 30, CancellationToken ct = default)
    {
        await EnsureDefaultOperationalSeedsAsync(ct);
        var jobs = await repository.ListJobRunsAsync(Math.Clamp(limit, 1, 100), ct);
        return jobs
            .Select(j => new SystemJobRunDto(j.Id, j.JobType, j.BusinessKey, j.Queue, j.Status, j.Attempt, j.ErrorMessage, j.TraceId, j.StartedAtUtc, j.CompletedAtUtc))
            .ToList();
    }

    public async Task<Outcome<RetryJobResultDto>> RetryJobAsync(
        Guid jobId,
        Guid actorId,
        string traceId,
        CancellationToken ct = default)
    {
        var job = await repository.FindJobRunAsync(jobId, ct);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure("SystemJobRun", jobId.ToString());
        }

        // Idempotency by BusinessKey: retrying an already succeeded business key must NOT duplicate side effects (#47 [O04])
        if (string.Equals(job.Status, "Succeeded", StringComparison.OrdinalIgnoreCase)
            || await repository.HasSucceededJobForBusinessKeyAsync(job.BusinessKey, ct))
        {
            return new RetryJobResultDto(job.Id, job.BusinessKey, "Succeeded", job.Attempt, WasIdempotentNoOp: true);
        }

        var now = clock.UtcNow;
        var oldJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });
        job.MarkRetried(traceId, now);
        var newJson = JsonSerializer.Serialize(new { job.Id, job.BusinessKey, job.Status, job.Attempt });

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actorId, job.Id, AuditAction.SystemJobRetried, oldJson, newJson, traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new RetryJobResultDto(job.Id, job.BusinessKey, job.Status, job.Attempt, WasIdempotentNoOp: false);
    }

    private async Task EnsureDefaultOperationalSeedsAsync(CancellationToken ct)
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

    private static SystemSettingDto ToDto(SystemSetting s) =>
        new(s.Key, s.Category, s.IsSecret ? MaskedSecretValue : s.TypedValue, s.IsSecret, s.Version, s.UpdatedAtUtc);

    private static FeatureFlagDto ToFlagDto(FeatureFlag f) =>
        new(f.Key, f.Scope, f.TargetLanguage, f.Enabled, f.Description, f.Version, f.UpdatedAtUtc);

    private static string SerializeAuditValue(string key, string value, int version) =>
        JsonSerializer.Serialize(new { key, value, version });
}
