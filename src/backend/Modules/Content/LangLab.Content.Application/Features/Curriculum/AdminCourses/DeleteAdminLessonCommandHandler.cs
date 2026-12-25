using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class DeleteAdminLessonCommandHandler(IAdminContentRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await repository.FindLessonByIdAsync(lessonId, cancellationToken);
        if (lesson is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        await repository.RemoveLessonAsync(lesson, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return Success.Value;
    }
}
