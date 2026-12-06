using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public sealed class LessonCmsHandler(
    ICmsRepository repository,
    IClock clock)
{
    public async Task<Outcome<IReadOnlyList<LessonCmsDetailDto>>> ReorderLessonsAsync(
        Guid moduleId,
        ReorderLessonsRequest request,
        CancellationToken cancellationToken = default)
    {
        var moduleCtx = await repository.FindModuleWithCourseAsync(moduleId, cancellationToken);
        if (moduleCtx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Module not found.");
        }

        var lessons = await repository.GetModuleLessonsOrderedAsync(moduleId, cancellationToken);
        if (request.OrderedLessonIds.Count != lessons.Count
            || !lessons.Select(l => l.Id).ToHashSet().SetEquals(request.OrderedLessonIds))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "orderedLessonIds",
                "Ordered lesson IDs must match all lessons in the module.");
        }

        var byId = lessons.ToDictionary(l => l.Id);
        for (var i = 0; i < request.OrderedLessonIds.Count; i++)
        {
            byId[request.OrderedLessonIds[i]].SetPosition(i + 1);
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return request.OrderedLessonIds.Select(id => MapLesson(byId[id])).ToArray();
    }

    public async Task<Outcome<LessonCmsDetailDto>> MoveLessonAsync(
        Guid lessonId,
        MoveLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var lessonCtx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (lessonCtx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var targetModuleCtx = await repository.FindModuleWithCourseAsync(request.TargetModuleId, cancellationToken);
        if (targetModuleCtx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ModuleNotFound, "Target module not found.");
        }

        var (lesson, sourceModule, sourceCourse) = lessonCtx.Value;
        var (targetModule, targetCourse) = targetModuleCtx.Value;

        // Cross-language move is strictly forbidden (#26 [B01])
        if (sourceCourse.TargetLanguage != targetCourse.TargetLanguage)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LessonCrossLanguageMoveForbidden,
                $"Cannot move a lesson from language '{sourceCourse.TargetLanguage.Value}' to '{targetCourse.TargetLanguage.Value}'.");
        }

        var targetLessons = await repository.GetModuleLessonsOrderedAsync(targetModule.Id, cancellationToken);
        var nextPosition = request.Position is > 0
            ? Math.Clamp(request.Position.Value, 1, targetLessons.Count + 1)
            : targetLessons.Count + 1;

        lesson.MoveToModule(targetModule.Id, nextPosition);

        // Normalize source module positions if moving across modules
        if (sourceModule.Id != targetModule.Id)
        {
            var remaining = (await repository.GetModuleLessonsOrderedAsync(sourceModule.Id, cancellationToken))
                .Where(l => l.Id != lesson.Id)
                .ToList();
            for (var i = 0; i < remaining.Count; i++)
            {
                remaining[i].SetPosition(i + 1);
            }
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }

    public async Task<Outcome<LessonCmsDetailDto>> GetLessonDetailAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        return MapLesson(ctx.Value.Lesson);
    }

    public async Task<Outcome<LessonCmsDetailDto>> SaveBlocksAsync(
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
        lesson.UpdateContentBlocks(
            request.ContentJson,
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            request.IsDemoPreview);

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

    public async Task<Outcome<IReadOnlyList<LessonRevisionDto>>> GetRevisionsAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var revisions = await repository.GetLessonRevisionsAsync(lessonId, cancellationToken);
        return revisions.Select(MapRevision).ToArray();
    }

    public async Task<Outcome<LessonCmsDetailDto>> RestoreRevisionAsync(
        Guid lessonId,
        Guid revisionId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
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

    public async Task<Outcome<LessonCmsDetailDto>> SubmitForReviewAsync(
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

    public async Task<Outcome<LessonCmsDetailDto>> ApproveReviewAsync(
        Guid lessonId,
        ReviewDecisionRequest request,
        Guid reviewerId,
        CancellationToken cancellationToken = default)
    {
        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, _) = ctx.Value;
        lesson.ApproveReview(reviewerId, request.Comment, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapLesson(lesson);
    }

    public async Task<Outcome<LessonCmsDetailDto>> RejectReviewAsync(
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
        lesson.RejectReview(reviewerId, request.Comment, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapLesson(lesson);
    }

    public async Task<Outcome<LessonCmsDetailDto>> PublishLessonAsync(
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

    public static LessonCmsDetailDto MapLesson(Lesson l) => new(
        l.Id,
        l.ModuleId,
        l.Slug,
        l.Title,
        l.Summary,
        l.TheoryText,
        l.ExamplesText,
        l.ContentJson,
        l.Position,
        l.Status,
        l.ReviewStatus,
        l.ReviewComment,
        l.SubmittedForReviewAtUtc,
        l.ReviewedBy,
        l.ReviewedAtUtc,
        l.PublishedRevisionId,
        l.IsDemoPreview,
        l.Version);

    public static LessonRevisionDto MapRevision(LessonRevision r) => new(
        r.Id,
        r.LessonId,
        r.TargetLanguage,
        r.RevisionNumber,
        r.Title,
        r.Summary,
        r.TheoryText,
        r.ExamplesText,
        r.ContentJson,
        r.ChangeSummary,
        r.IsPublishedSnapshot,
        r.CreatedBy,
        r.CreatedAtUtc);
}
