using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public static class ImportConstants
{
    public const string SpanishLessonsAdapterName = "spanish-lessons";
    public const string DefaultStarterCourseSlug = "spanish-starter-a1";
    public const string DefaultStarterCourseTitle = "Іспанська з нуля (A1)";
    public const string DefaultStarterCourseSummary = "Стартовий курс іспанської мови з поясненнями українською та живими прикладами.";
    public const string DefaultStarterLevelCode = "A1";
}

public sealed record ImportedLessonInput(
    string SourceKey,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position);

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
    IReadOnlyList<ImportedModuleInput> Modules);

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
