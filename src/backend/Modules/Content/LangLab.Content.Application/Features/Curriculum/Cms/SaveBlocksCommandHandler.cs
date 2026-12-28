using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class SaveBlocksCommandHandler(
    ILessonEditor repository,
    IClock clock)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
        Guid lessonId,
        SaveLessonBlocksRequest request,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var validationError = await LessonBlocksValidator.ValidateAsync(request.ContentJson, repository, cancellationToken);
        if (validationError is not null)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "contentJson",
                validationError,
                ContentErrorCodes.LessonInvalidBlocks);
        }

        var (lesson, _, course) = ctx.Value;
        if (request.ExpectedVersion.HasValue && request.ExpectedVersion != lesson.Version)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson has been modified by another user.");

        lesson.UpdateContentBlocks(
            request.ContentJson,
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            request.IsDemoPreview,
            request.Status);

        var nextRev = await repository.GetNextRevisionNumberAsync(lesson.Id, cancellationToken);
        var revision = LessonRevision.Create(
            lesson.Id,
            course.TargetLanguage.Value,
            nextRev,
            lesson.Title,
            lesson.Summary,
            lesson.TheoryText,
            lesson.ExamplesText,
            lesson.ContentJson,
            string.IsNullOrWhiteSpace(request.ChangeSummary) ? $"Saved revision #{nextRev}" : request.ChangeSummary,
            isPublishedSnapshot: false,
            createdBy: actorUserId,
            createdAtUtc: clock.UtcNow);

        await repository.AddRevisionAsync(revision, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
