using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Cms.LessonRevisionMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class GetLessonRevisionsQueryHandler(ILessonEditor repository)
{
    public async Task<Outcome<IReadOnlyList<LessonRevisionDto>>> HandleAsync(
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
}
