using LangLab.Identity.Domain.Entities;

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
