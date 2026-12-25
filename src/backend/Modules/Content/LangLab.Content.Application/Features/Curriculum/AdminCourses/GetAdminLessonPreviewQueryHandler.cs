using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class GetAdminLessonPreviewQueryHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminLessonPreviewDto>> HandleAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var preview = await repository.FindLessonPreviewAsync(lessonId, cancellationToken);
        if (preview is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        return preview;
    }
}
