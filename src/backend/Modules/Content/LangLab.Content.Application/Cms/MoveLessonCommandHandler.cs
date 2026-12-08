using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Cms;

public sealed class MoveLessonCommandHandler(ICmsRepository repository)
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
}
