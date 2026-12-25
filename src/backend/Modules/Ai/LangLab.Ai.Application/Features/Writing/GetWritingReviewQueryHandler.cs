using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Writing.AiWritingReviewRules;

namespace LangLab.Ai.Application.Features.Writing;

public sealed class GetWritingReviewQueryHandler(IWritingReviewRepository repository)
{
    public async Task<Outcome<WritingReviewDto>> HandleAsync(
        Guid userId,
        Guid reviewId,
        CancellationToken cancellationToken = default)
    {
        var review = await repository.FindReviewByIdAsync(reviewId, cancellationToken);
        if (review is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.WritingReviewNotFound,
                "Writing review was not found.");
        }

        if (review.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.WritingReviewForbidden,
                "You do not have access to this writing review.");
        }

        return MapDto(review);
    }
}
