using Microsoft.Data.SqlClient;
using LangLab.Identity.Application.Features.Privacy;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using LangLab.Identity.Domain.Enums;
using LangLab.BuildingBlocks.Infrastructure.Persistence;

namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class PrivacyRequestRepository(IdentityDbContext db) : IPrivacyRequestRepository
{
    public Task<List<DataRequest>> ListOwnAsync(Guid userId, CancellationToken ct) =>
        db.DataRequests.AsNoTracking().Where(r => r.OwnerId == userId).OrderByDescending(r => r.CreatedAtUtc).Take(20).ToListAsync(ct);
    public Task<DataRequest?> FindOwnAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.DataRequests.SingleOrDefaultAsync(r => r.Id == id && r.OwnerId == userId, ct);
    public Task<User?> FindUserAsync(Guid userId, CancellationToken ct) => db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
    public async Task<bool> TryStartDeletionAsync(DataRequest deletion, CancellationToken ct)
    {
        db.DataRequests.Add(deletion);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            db.ChangeTracker.Clear();
            if (!await db.DataRequests.AnyAsync(r => r.Id == deletion.Id && r.OwnerId == deletion.OwnerId &&
                    r.Type == DataRequestType.Delete, ct)) throw;
            return false;
        }
    }

    public async Task SaveCompletionAsync(DataRequest deletion, AuditEntry audit, CancellationToken ct)
    {
        db.AuditEntries.Add(audit);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            if (!await db.DataRequests.AnyAsync(r => r.Id == deletion.Id && r.OwnerId == deletion.OwnerId &&
                    r.Type == DataRequestType.Delete && r.Status == DataRequestStatus.Completed, ct))
                throw;
        }
    }

    private IQueryable<DataRequest> PendingDeletions =>
        db.DataRequests.Where(r => r.Type == DataRequestType.Delete && r.Status == DataRequestStatus.Pending);
    public Task<DataRequest?> FindPendingDeletionAsync(Guid userId, CancellationToken ct) =>
        PendingDeletions.SingleOrDefaultAsync(r => r.OwnerId == userId, ct);
    public Task<List<Guid>> PendingDeletionOwnersAsync(CancellationToken ct) =>
        PendingDeletions.OrderBy(r => r.CreatedAtUtc).Select(r => r.OwnerId).ToListAsync(ct);
    public void Add(DataRequest request) => db.DataRequests.Add(request);
    public void Audit(AuditEntry audit) => db.AuditEntries.Add(audit);
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
