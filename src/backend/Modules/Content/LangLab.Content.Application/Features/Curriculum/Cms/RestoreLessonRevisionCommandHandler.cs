using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class RestoreLessonRevisionCommandHandler(
    ILessonEditor repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        Guid revisionId,
        Guid actorUserId,
        CancellationToken cancellationToken = default,
        int? expectedVersion = null)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var revision = await repository.FindRevisionByIdAsync(lessonId, revisionId, cancellationToken);
        if (revision is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonRevisionNotFound, "Lesson revision not found.");
        }

        var (lesson, _, course) = ctx.Value;
        if (expectedVersion is int version && version != lesson.Version)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson has changed.");
        if (await LessonBlocksValidator.ValidateAsync(revision.ContentJson, repository, cancellationToken) is { } invalid)
            return (DomainFailure)ValidationFailure.ForField("contentJson", invalid, ContentErrorCodes.LessonInvalidBlocks);
        lesson.UpdateContentBlocks(
            revision.ContentJson,
            revision.Title,
            revision.Summary,
            revision.TheoryText,
            revision.ExamplesText);

        var nextRev = await repository.GetNextRevisionNumberAsync(lesson.Id, cancellationToken);
        var auditRev = LessonRevision.Create(
            lesson.Id,
            course.TargetLanguage.Value,
            nextRev,
            lesson.Title,
            lesson.Summary,
            lesson.TheoryText,
            lesson.ExamplesText,
            lesson.ContentJson,
            $"Restored from revision #{revision.RevisionNumber}",
            isPublishedSnapshot: false,
            createdBy: actorUserId,
            createdAtUtc: clock.UtcNow);

        await repository.AddRevisionAsync(auditRev, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
