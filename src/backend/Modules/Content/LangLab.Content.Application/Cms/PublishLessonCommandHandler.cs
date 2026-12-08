using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Cms;

public sealed class PublishLessonCommandHandler(
    ICmsRepository repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        Guid publisherId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, course) = ctx.Value;
        if (lesson.ReviewStatus == LessonReviewStatus.Rejected)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LessonReviewWorkflowInvalid,
                "Cannot publish a rejected lesson. Address review comments first.");
        }

        var nextRev = await repository.GetNextRevisionNumberAsync(lesson.Id, cancellationToken);
        var publishedRev = LessonRevision.Create(
            lesson.Id,
            course.TargetLanguage.Value,
            nextRev,
            lesson.Title,
            lesson.Summary,
            lesson.TheoryText,
            lesson.ExamplesText,
            lesson.ContentJson,
            $"Published snapshot #{nextRev}",
            isPublishedSnapshot: true,
            createdBy: publisherId,
            createdAtUtc: clock.UtcNow);

        await repository.AddRevisionAsync(publishedRev, cancellationToken);
        lesson.PublishWithRevision(publishedRev.Id);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
