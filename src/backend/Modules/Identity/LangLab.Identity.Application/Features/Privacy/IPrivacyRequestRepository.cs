using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Privacy;

public interface IPrivacyRequestRepository
{
    Task<List<DataRequest>> ListOwnAsync(Guid userId, CancellationToken ct);
    Task<DataRequest?> FindOwnAsync(Guid userId, Guid id, CancellationToken ct);
    Task<User?> FindUserAsync(Guid userId, CancellationToken ct);
    Task<bool> TryStartDeletionAsync(DataRequest deletion, CancellationToken ct);
    Task<DataRequest?> FindPendingDeletionAsync(Guid userId, CancellationToken ct);
    Task SaveCompletionAsync(DataRequest deletion, AuditEntry audit, CancellationToken ct);
    Task<List<Guid>> PendingDeletionOwnersAsync(CancellationToken ct);
    void Add(DataRequest request);
    void Audit(AuditEntry audit);
    Task SaveChangesAsync(CancellationToken ct);
}
