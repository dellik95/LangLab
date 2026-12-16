using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.SystemOps;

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
    Task<bool> CanRetryEmailAsync(Guid id, CancellationToken ct);
    Task<bool> TrySaveRetryAsync(CancellationToken ct);
}
