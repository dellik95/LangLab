using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Cms;

public sealed class GetLessonDetailQueryHandler(ICmsRepository repository)
{
    public async Task<Outcome<LessonCmsDetailDto>> HandleAsync(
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
}
