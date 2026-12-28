using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Application.Common.Constants;
using Microsoft.Data.SqlClient;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Application.Features.SystemOps;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class SystemOpsRepository(IdentityDbContext db) : ISystemOpsRepository
{
    public async Task<IReadOnlyList<SystemSetting>> ListSettingsAsync(CancellationToken ct) =>
        await db.SystemSettings.OrderBy(s => s.Category).ThenBy(s => s.Key).ToListAsync(ct);

    public Task<SystemSetting?> FindSettingAsync(string key, CancellationToken ct) =>
        db.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct);

    public Task AddSettingAsync(SystemSetting setting, CancellationToken ct) =>
        db.SystemSettings.AddAsync(setting, ct).AsTask();

    public async Task<IReadOnlyList<FeatureFlag>> ListFeatureFlagsAsync(CancellationToken ct) =>
        await db.FeatureFlags.OrderBy(f => f.Key).ToListAsync(ct);

    public Task<FeatureFlag?> FindFeatureFlagAsync(string key, CancellationToken ct) =>
        db.FeatureFlags.FirstOrDefaultAsync(f => f.Key == key, ct);

    public Task AddFeatureFlagAsync(FeatureFlag flag, CancellationToken ct) =>
        db.FeatureFlags.AddAsync(flag, ct).AsTask();

    public async Task<IReadOnlyList<SystemJobRun>> ListJobRunsAsync(int limit, CancellationToken ct) =>
        await db.SystemJobRuns.OrderByDescending(j => j.StartedAtUtc).ThenBy(j => j.Id).Take(limit).ToListAsync(ct);

    public Task<SystemJobRun?> FindJobRunAsync(Guid id, CancellationToken ct) =>
        db.SystemJobRuns.FirstOrDefaultAsync(j => j.Id == id, ct);

    public Task<bool> HasSucceededJobForBusinessKeyAsync(string businessKey, CancellationToken ct) =>
        db.SystemJobRuns.AsNoTracking().AnyAsync(j => j.BusinessKey == businessKey && j.Status == nameof(SystemJobStatus.Succeeded), ct);

    public Task AddJobRunAsync(SystemJobRun run, CancellationToken ct) =>
        db.SystemJobRuns.AddAsync(run, ct).AsTask();

    public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct) =>
        db.AuditEntries.AddAsync(entry, ct).AsTask();


    public Task<bool> CanRetryEmailAsync(Guid id, CancellationToken ct) =>
        db.OutboxMessages.AsNoTracking().AnyAsync(m => m.Id == id && m.ProcessedAtUtc == null &&
            OutboxMessageTypes.EmailTypes.Contains(m.Type), ct);

    public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number) &&
            ex.Entries.Any(e => e.Entity is SystemSetting))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
