using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public static class ImportConstants
{
    public const string SpanishLessonsAdapterName = "spanish-lessons";
    public const int StarterCourseLastUnitNumber = 16;

    public const string DefaultStarterCourseSlug = "spanish-starter-a1";
    public const string DefaultStarterCourseTitle = "Іспанська з нуля (A1)";
    public const string DefaultStarterCourseSummary = "Повний стартовий курс іспанської мови (4 модулі · 16 інтерактивних уроків): алфавіт, читання, знайомство, місто, їжа, ресторани та повторення A1.";
    public const string DefaultStarterLevelCode = "A1";
    public const string DefaultStarterCoverUrl = "/images/course-cover-spain.jpg";

    public const string DefaultEverydayCourseSlug = "spanish-everyday-a2";
    public const string DefaultEverydayCourseTitle = "Іспанська для життя та подорожей (A2)";
    public const string DefaultEverydayCourseSummary = "Поглиблений курс розмовної іспанської (5 модулів · 19 інтерактивних уроків): минулий час, герундій, неправильні та зворотні дієслова, наказовий спосіб і жива мова Іспанії.";
    public const string DefaultEverydayLevelCode = "A2";
    public const string DefaultEverydayCoverUrl = "/images/hero-spain.jpg";
    public const string HandbookSchemaVersion = "langlab.handbook.v1";
    public const int DefaultLessonXpReward = 50;
}

public sealed record ImportedLessonInput(
    string SourceKey,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    string? ContentJson = null);

public sealed record ImportedModuleInput(
    string SourceKey,
    string Title,
    string Summary,
    int Position,
    IReadOnlyList<ImportedLessonInput> Lessons);

public sealed record ImportedCourseInput(
    string SourceKey,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    IReadOnlyList<ImportedModuleInput> Modules,
    string? CoverUrl = null);

public sealed record ImportSummaryReport(
    string Adapter,
    string TargetLanguage,
    bool DryRun,
    int CreatedCourses,
    int CreatedModules,
    int CreatedLessons,
    int UpdatedLessons,
    int SkippedLessons,
    int ConflictCount,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);

public interface IContentSourceAdapter
{
    string AdapterName { get; }
    Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(
        string sourcePath,
        string targetLanguage,
        CancellationToken cancellationToken = default);
}

public interface IContentImportRepository
{
    Task<ImportMap?> FindImportMapAsync(string sourceKey, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CourseModule?> FindModuleByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Lesson?> FindLessonByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task AddImportMapAsync(ImportMap map, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
