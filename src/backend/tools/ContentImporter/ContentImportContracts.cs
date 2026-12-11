using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public static class ImportConstants
{
    public const string SpanishLessonsAdapterName = "spanish-lessons";
    public const int StarterCourseLastUnitNumber = 16;

    public const string DefaultStarterCourseSlug = "spanish-starter-a1";
    public const string DefaultStarterCourseTitle = "Іспанська з нуля (A1)";
    public const string DefaultStarterCourseSummary = "Повний курс іспанської з нуля (8 модулів · 39 інтерактивних уроків): алфавіт, читання, займенники та дієвідмінювання, ключові дієслова, питання, родина, дім, місто, гастрономія, шопінг, здоров’я, плани, культура Іспанії та фінальний чеклист A1.";
    public const string DefaultStarterLevelCode = "A1";
    public const string DefaultStarterCoverUrl = "/images/course-cover-spain.jpg";

    public const string DefaultEverydayCourseSlug = "spanish-everyday-a2";
    public const string DefaultEverydayCourseTitle = "Іспанська для життя та подорожей (A2)";
    public const string DefaultEverydayCourseSummary = "Поглиблений курс розмовної іспанської (5 модулів · 19 інтерактивних уроків): минулий час, герундій, неправильні та зворотні дієслова, наказовий спосіб, покупки на ринку і жива мова Іспанії.";
    public const string DefaultEverydayLevelCode = "A2";
    public const string DefaultEverydayCoverUrl = "/images/onboarding-arch.jpg";

    public const string DefaultFluencyCourseSlug = "spanish-fluency-b1";
    public const string DefaultFluencyCourseTitle = "Впевнена іспанська для життя й роботи (B1)";
    public const string DefaultFluencyCourseSummary = "Курс середнього рівня (3 модулі · 6 інтерактивних уроків): розповіді про минуле (Indefinido vs Imperfecto), por vs para, умовний спосіб Subjuntivo, майбутній і умовний часи, співбесіда та аргументація.";
    public const string DefaultFluencyLevelCode = "B1";
    public const string DefaultFluencyCoverUrl = "/images/auth-tower.jpg";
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
    string? ContentJson = null,
    bool IsDemoPreview = false);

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
    string? CoverUrl = null,
    string? Program = null);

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
