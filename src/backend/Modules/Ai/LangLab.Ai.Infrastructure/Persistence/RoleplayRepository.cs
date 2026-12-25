using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Application.Features.Roleplay;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class RoleplayRepository(AiDbContext dbContext) : IRoleplayRepository
{
    public async Task<IReadOnlyList<RoleplaySession>> GetUserSessionsAsync(
        Guid ownerId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoleplaySessions
            .AsNoTracking()
            .Where(s => s.OwnerUserId == ownerId)
            .OrderByDescending(s => s.UpdatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<RoleplaySession?> FindSessionByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default) =>
        dbContext.RoleplaySessions
            .FirstOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public Task AddSessionAsync(RoleplaySession session, CancellationToken cancellationToken = default)
    {
        dbContext.RoleplaySessions.Add(session);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
