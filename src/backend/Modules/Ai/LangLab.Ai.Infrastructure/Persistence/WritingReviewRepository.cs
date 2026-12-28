using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Application.Features.Roleplay;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class WritingReviewRepository(AiDbContext dbContext) : IWritingReviewRepository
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
