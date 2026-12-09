using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Cms;

public sealed class SubmitForReviewCommandHandler(
    ICmsRepository repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, _) = ctx.Value;
        lesson.SubmitForReview(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapLesson(lesson);
    }
}
