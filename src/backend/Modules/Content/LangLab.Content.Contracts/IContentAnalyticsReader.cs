using LangLab.BuildingBlocks.Domain.ValueObjects;

namespace LangLab.Content.Contracts;

public sealed record TopCourseAnalyticsDto(
    Guid CourseId,
    string Slug,
    string Title,
    string TargetLanguage,
    string LevelCode,
    int Enrollments,
    int CompletedLessonsCount,
    int PublishedLessonsCount,
    int CompletionRatePercent);

public sealed record LearningDay(int Active, int Lessons, int Practice);
public sealed record LearningAnalytics(int Active, int PreviousActive, int Lessons, int PreviousLessons, int Practice, int PreviousPractice, double AverageScore,
    IReadOnlyList<TopCourseAnalyticsDto> Courses, Dictionary<DateOnly, LearningDay> Days);

public interface IContentAnalyticsReader
{
    Task<LearningAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, LanguageCode? langCodeFilter, CancellationToken cancellationToken);
}
