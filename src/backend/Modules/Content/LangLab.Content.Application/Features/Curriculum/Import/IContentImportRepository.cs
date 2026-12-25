using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Import;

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
    Task UpsertLocalizedTextAsync(
        string entityType,
        Guid entityId,
        string field,
        string locale,
        string value,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseModule>> FindModulesByCourseIdAsync(
        Guid courseId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Lesson>> FindLessonsByCourseIdAsync(
        Guid courseId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ImportMap>> FindImportMapsBySourceKeysAsync(
        IReadOnlyCollection<string> sourceKeys,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ImportImage>> FindImagesAsync(string language, CancellationToken ct);
    Task<LessonEnrichmentReport> StageAssetsAsync(string language, IReadOnlyList<ImportLesson> lessons,
        IReadOnlyList<MediaAsset> images, bool preview, CancellationToken ct);
    Task ExecuteAtomicallyAsync(Func<CancellationToken, Task> apply, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
