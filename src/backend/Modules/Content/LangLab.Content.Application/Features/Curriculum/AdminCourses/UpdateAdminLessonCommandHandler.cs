using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminLessonMapping;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class UpdateAdminLessonCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminLessonDetailDto>> HandleAsync(
        Guid lessonId,
        UpdateLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var lesson = await repository.FindLessonByIdAsync(lessonId, cancellationToken);
        if (lesson is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var position = Math.Max(ContentLimits.InitialPosition, request.Position);
        var module = position == lesson.Position ? null :
            await repository.FindModuleWithLessonsAsync(lesson.ModuleId, cancellationToken);
        if (position != lesson.Position && (module is null || module.Lessons.Any(l => l.Position == position)))
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ModuleVersionConflict, "Lesson position is unavailable.");

        var updateOutcome = lesson.Update(
            request.Title,
            request.Summary,
            request.TheoryText,
            request.ExamplesText,
            request.Position,
            request.Status,
            request.ExpectedVersion,
            markManuallyEdited: true);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        module?.RecordLessonOrderChange();
        await repository.MarkImportManuallyEditedAsync(lesson.Id, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
