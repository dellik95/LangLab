using LangLab.Identity.Application.Privacy;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class PrivacyRequestRepository(IdentityDbContext db) : IPrivacyRequestRepository
{
    public Task<List<DataRequest>> ListOwnAsync(Guid userId, CancellationToken ct) =>
        db.DataRequests.AsNoTracking().Where(r => r.OwnerId == userId).OrderByDescending(r => r.CreatedAtUtc).Take(20).ToListAsync(ct);
    public Task<DataRequest?> FindOwnAsync(Guid userId, Guid id, CancellationToken ct) =>
        db.DataRequests.SingleOrDefaultAsync(r => r.Id == id && r.OwnerId == userId, ct);
    public Task<User?> FindUserAsync(Guid userId, CancellationToken ct) => db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
    public void Add(DataRequest request, AuditEntry audit)
    {
        db.DataRequests.Add(request);
        db.AuditEntries.Add(audit);
    }
    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
