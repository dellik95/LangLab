using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Writing;

public interface IWritingReviewRepository
{
    Task<IReadOnlyList<WritingReview>> GetUserReviewsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<WritingReview?> FindReviewByIdAsync(Guid reviewId, CancellationToken cancellationToken = default);
    Task AddReviewAsync(WritingReview review, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
