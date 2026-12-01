using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Progress;

public sealed record PublishedLessonMeta(
    Guid LessonId,
    string LessonTitle,
    Guid ModuleId,
    string ModuleTitle,
    int ModulePosition,
    int LessonPosition,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string CourseLevelCode,
    string? CourseCoverUrl,
    string TargetLanguage,
    string? ContentJson);

public interface IStudentProgressRepository
{
    Task<PublishedLessonMeta?> FindPublishedLessonMetaAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublishedLessonMeta>> GetPublishedLessonsByLanguageAsync(
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task<LessonProgress?> FindLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default);

    Task AddLessonProgressAsync(
        LessonProgress progress,
        CancellationToken cancellationToken = default);

    Task<bool> HasActivityEventAsync(
        string eventId,
        CancellationToken cancellationToken = default);

    Task AddActivityAsync(
        LearningActivity activity,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LearningActivity>> GetActivitiesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> GetStudySecondsOnLocalDateAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default);

    Task<bool> HasXpTransactionAsync(
        Guid userId,
        string eventKey,
        CancellationToken cancellationToken = default);

    Task AddXpTransactionAsync(
        XpTransaction transaction,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<XpTransaction>> GetXpTransactionsInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default);

    Task<int> GetCompletedLessonsCountForLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task<UserLanguageStats?> FindUserLanguageStatsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task AddUserLanguageStatsAsync(
        UserLanguageStats stats,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
