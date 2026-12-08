using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.AdminCourses.AdminLessonMapping;

namespace LangLab.Content.Application.AdminCourses;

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

        await repository.MarkImportManuallyEditedAsync(lesson.Id, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapLesson(lesson);
    }
}
