using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using static LangLab.Ai.Application.Features.Writing.AiWritingReviewRules;

namespace LangLab.Ai.Application.Features.Writing;

public sealed class ListWritingReviewsQueryHandler(IWritingReviewRepository repository)
{
    public async Task<IReadOnlyList<WritingReviewSummaryDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var reviews = await repository.GetUserReviewsAsync(userId, clamped, cancellationToken);
        return reviews.Select(MapSummary).ToArray();
    }

    private static WritingReviewSummaryDto MapSummary(WritingReview review)
    {
        var annotations = ParseAnnotations(review.AnnotationsJson);
        var preview = review.SourceText.Length > 100
            ? review.SourceText[..100].TrimEnd() + "…"
            : review.SourceText;

        return new WritingReviewSummaryDto(
            review.Id,
            review.TargetLanguage,
            review.InstructionLocale,
            review.LevelCode,
            review.WritingType,
            review.SourceVersion,
            preview,
            review.OverallScore,
            annotations.Count,
            review.CreatedAtUtc);
    }
}
