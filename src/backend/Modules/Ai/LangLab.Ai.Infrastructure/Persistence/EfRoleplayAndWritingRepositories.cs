using LangLab.Ai.Application.Writing;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfRoleplayRepository(AiDbContext dbContext) : IRoleplayRepository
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

public sealed class EfWritingReviewRepository(AiDbContext dbContext) : IWritingReviewRepository
{
    public async Task<IReadOnlyList<WritingReview>> GetUserReviewsAsync(
        Guid ownerId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.WritingReviews
            .AsNoTracking()
            .Where(r => r.OwnerUserId == ownerId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<WritingReview?> FindReviewByIdAsync(
        Guid reviewId,
        CancellationToken cancellationToken = default) =>
        dbContext.WritingReviews
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == reviewId, cancellationToken);

    public Task AddReviewAsync(WritingReview review, CancellationToken cancellationToken = default)
    {
        dbContext.WritingReviews.Add(review);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
