using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Recovery;

public sealed record RecoveryAccount(string PlanCode, long BillingPlanRevision);
public sealed record CompletedDeletion(Guid OwnerId, DateTimeOffset? CompletedAtUtc);

public sealed class IdentityRecovery(IdentityDbContext db)
{
    public Task<RecoveryAccount?> FindAccountAsync(Guid id, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == id && u.Status != UserStatus.Deleted
                && !db.DataRequests.Any(r => r.OwnerId == id && r.Type == DataRequestType.Delete))
            .Select(u => new RecoveryAccount(u.PlanCode, u.BillingPlanRevision)).SingleOrDefaultAsync(ct);

    public Task<CompletedDeletion?> FindDeletionAsync(Guid id, CancellationToken ct) =>
        (from r in db.DataRequests.AsNoTracking()
         join u in db.Users on r.OwnerId equals u.Id
         where r.Id == id && r.Type == DataRequestType.Delete &&
             r.Status == DataRequestStatus.Completed && r.CompletedAtUtc != null && u.Status == UserStatus.Deleted
         select new CompletedDeletion(r.OwnerId, r.CompletedAtUtc)).SingleOrDefaultAsync(ct);
}
