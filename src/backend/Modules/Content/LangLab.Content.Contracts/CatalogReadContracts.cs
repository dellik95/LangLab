namespace LangLab.Content.Contracts;

public sealed record PublicDemoLessonDto(
    Guid LessonId,
    string CourseTitle,
    string LevelCode,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson);

public sealed record PublicLanguageDemoResponse(
    string Code,
    string Slug,
    string NativeName,
    string DefaultVariant,
    string AccentColor,
    int PublishedCoursesCount,
    int PublishedLessonsCount,
    PublicDemoLessonDto? DemoLesson);

public sealed record IndexableLesson(Guid CourseId, Guid LessonId, Guid? RevisionId, string Language,
    string Locale, string Level, bool Published, string Visibility, string Title, string Text);

public interface IPublicDemoReader
{
    Task<PublicLanguageDemoResponse?> GetDemoAsync(string code, CancellationToken ct, string? locale = null);
}

public sealed record MediaStorageUsageSnapshot(long Bytes, int Files);

public interface ICatalogStatistics
{
    Task<(int Courses, int Lessons)> GetCountsAsync(CancellationToken ct);
    MediaStorageUsageSnapshot MeasureMediaStorage(CancellationToken ct);
}

public interface ILessonIndexSource
{
    IAsyncEnumerable<IndexableLesson> ReadLessonsForIndexAsync(CancellationToken ct);
    IAsyncEnumerable<IndexableLesson> ReadCandidateLessonsAsync(Guid[] lessonIds, CancellationToken ct);
}
