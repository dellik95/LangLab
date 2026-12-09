using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Vocabulary.LearningPaths;

public sealed class GetCoursePathQueryHandler(
    ILearningPathRepository repository,
    GetLearningPathQueryHandler getLearningPathQuery)
{
    public async Task<Outcome<LearningPathDto>> HandleAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseByIdWithGraphAsync(courseId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return await getLearningPathQuery.HandleAsync(userId, course.TargetLanguage.Value, course.Slug, cancellationToken);
    }
}
