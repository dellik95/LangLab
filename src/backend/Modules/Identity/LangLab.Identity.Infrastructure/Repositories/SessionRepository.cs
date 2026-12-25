using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class SessionRepository(IdentityDbContext dbContext) : ISessionRepository
{
    public Task<User?> FindUserWithAuthDataByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.LanguageProfiles)
            .Include(u => u.RoleAssignments)
                .ThenInclude(ra => ra.Role)
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

    public Task<User?> FindUserWithAuthDataByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Users
            .AsSplitQuery()
            .Include(u => u.Profile)
            .Include(u => u.LanguageProfiles)
            .Include(u => u.RoleAssignments)
                .ThenInclude(ra => ra.Role)
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<RefreshSession?> FindRefreshSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        dbContext.RefreshSessions.SingleOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);

    public Task<RefreshSession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        dbContext.RefreshSessions.SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<RefreshSession>> FindSessionsByFamilyIdAsync(Guid familyId, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshSessions
            .Where(s => s.FamilyId == familyId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RefreshSession>> FindActiveSessionsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.RefreshSessions
            .Where(s => s.UserId == userId && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

    public Task AddRefreshSessionAsync(RefreshSession session, CancellationToken cancellationToken = default)
    {
        dbContext.RefreshSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
