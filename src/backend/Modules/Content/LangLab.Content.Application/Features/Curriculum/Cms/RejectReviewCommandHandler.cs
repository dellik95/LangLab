using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class RejectReviewCommandHandler(
    ILessonEditor repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        ReviewDecisionRequest request,
        Guid reviewerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Comment))
        {
            return (DomainFailure)ValidationFailure.ForField("comment", "Rejection comment is required.");
        }

        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, _) = ctx.Value;
        if (request.ExpectedVersion is int version && version != lesson.Version)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson has changed.");
        lesson.RejectReview(reviewerId, request.Comment, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapLesson(lesson);
    }
}
