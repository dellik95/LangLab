using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class MoveLessonCommandHandler(ILessonEditor repository)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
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
        if (request.ExpectedVersion is int version && version != lesson.Version)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonVersionConflict, "Lesson has changed.");
        var (targetModule, targetCourse) = targetModuleCtx.Value;

        // Cross-language move is strictly forbidden (#26 [B01])
        if (sourceCourse.TargetLanguage != targetCourse.TargetLanguage)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LessonCrossLanguageMoveForbidden,
                $"Cannot move a lesson from language '{sourceCourse.TargetLanguage.Value}' to '{targetCourse.TargetLanguage.Value}'.");
        }

        var targetLessons = await repository.GetModuleLessonsOrderedAsync(targetModule.Id, cancellationToken);
        var ordered = targetLessons.Where(l => l.Id != lesson.Id).ToList();
        if (ordered.Any(l => string.Equals(l.Slug, lesson.Slug, StringComparison.OrdinalIgnoreCase)))
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.LessonDuplicateSlug, "Lesson slug is already in use.");
        var position = request.Position is > 0 ? Math.Min(request.Position.Value, ordered.Count + 1) : ordered.Count + 1;
        targetModule.RecordLessonOrderChange();
        lesson.MoveByEditor(targetModule.Id, position);
        ordered.Insert(position - 1, lesson);
        for (var i = 0; i < ordered.Count; i++)
            if (ordered[i].Position != i + 1) ordered[i].SetPosition(i + 1);

        // Normalize source module positions if moving across modules
        if (sourceModule.Id != targetModule.Id)
        {
            sourceModule.RecordLessonOrderChange();
            var remaining = (await repository.GetModuleLessonsOrderedAsync(sourceModule.Id, cancellationToken))
                .Where(l => l.Id != lesson.Id)
                .ToList();
            for (var i = 0; i < remaining.Count; i++)
            {
                if (remaining[i].Position != i + 1) remaining[i].SetPosition(i + 1);
            }
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
