using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public interface ISourceDocumentExtractor
{
    IReadOnlyCollection<string> SupportedExtensions { get; }
    Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default);
}

public interface ISourceDocumentExtractorRegistry
{
    bool CanHandle(string fileName);
    Task<SourceDocumentExtraction> ExtractAsync(
        byte[] bytes,
        string fileName,
        CancellationToken cancellationToken = default);
}

public interface IMediaStorageService
{
    Task<string> SaveAsync(string storageKey, Stream content, string contentType, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}

public interface ICmsRepository
{
    Task<(Lesson Lesson, CourseModule Module, Course Course)?> FindLessonWithContextAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<(CourseModule Module, Course Course)?> FindModuleWithCourseAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Lesson>> GetModuleLessonsOrderedAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<int> GetNextRevisionNumberAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task AddRevisionAsync(LessonRevision revision, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LessonRevision>> GetLessonRevisionsAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<LessonRevision?> FindRevisionByIdAsync(Guid lessonId, Guid revisionId, CancellationToken cancellationToken = default);

    Task AddMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default);
    Task<MediaAsset?> FindMediaAssetByIdAsync(Guid assetId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MediaAsset>> FindMediaAssetsByIdsAsync(IReadOnlyCollection<Guid> assetIds, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<MediaAsset> Items, int TotalCount)> QueryMediaAssetsAsync(
        string? search,
        MediaAssetKind? kind,
        string? language,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task RemoveMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default);

    Task<Course?> FindCourseTreeByIdAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseTreeBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task AddImportJobAsync(ContentImportJob job, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContentImportJob>> GetRecentImportJobsAsync(int limit, CancellationToken cancellationToken = default);

    Task AddIssueReportAsync(ContentIssueReport report, CancellationToken cancellationToken = default);
    Task<ContentIssueReport?> FindIssueReportByIdAsync(Guid issueId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<(ContentIssueReport Report, string LessonTitle, string CourseTitle)> Items, int TotalCount)> QueryIssueReportsAsync(
        ContentIssueStatus? status,
        string? targetLanguage,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<ContentHealthSummaryDto> ComputeContentHealthAsync(string? targetLanguage, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CustomBlockTemplate>> GetCustomBlockTemplatesAsync(string? targetLanguage, CancellationToken cancellationToken = default);
    Task<CustomBlockTemplate?> FindCustomBlockTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default);
    Task RemoveCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default);
}
