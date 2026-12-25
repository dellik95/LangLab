using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class SubmitForReviewCommandHandler(
    ILessonEditor repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        Guid actorUserId,
        CancellationToken cancellationToken = default,
        int? expectedVersion = null)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, _) = ctx.Value;
        if (expectedVersion is int version && version != lesson.Version)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson has changed.");
        lesson.SubmitForReview(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapLesson(lesson);
    }
}
