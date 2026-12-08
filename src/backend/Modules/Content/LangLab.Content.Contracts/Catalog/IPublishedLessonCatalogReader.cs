namespace LangLab.Content.Contracts;

public sealed record PublishedLessonRefDto(
    Guid LessonId,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string LessonTitle,
    string LevelCode,
    int EstimatedMinutes);

/// <summary>
/// Cross-module read-only contract allowing AI Study Planner (#43) to validate generated
/// lesson references strictly against published courses and lessons.
/// </summary>
public interface IPublishedLessonCatalogReader
{
    Task<IReadOnlyList<PublishedLessonRefDto>> GetPublishedLessonsAsync(
        string targetLanguage,
        CancellationToken cancellationToken = default);
}
