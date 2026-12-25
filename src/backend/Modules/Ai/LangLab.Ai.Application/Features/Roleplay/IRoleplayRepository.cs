using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Roleplay;

public interface IRoleplayRepository
{
    Task<IReadOnlyList<RoleplaySession>> GetUserSessionsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<RoleplaySession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task AddSessionAsync(RoleplaySession session, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
