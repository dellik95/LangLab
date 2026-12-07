using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Catalog;

public sealed record CatalogCoursesQuery(
    string? Search = null,
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    string? LevelCode = null,
    int Page = ContentPaginationDefaults.DefaultPage,
    int PageSize = ContentPaginationDefaults.DefaultPageSize,
    string? Program = null);

public sealed record PublicCourseCardDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    int ModuleCount,
    int LessonCount,
    string? Program = null);

public sealed record PagedPublicCatalogResponse(
    IReadOnlyList<PublicCourseCardDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record PublicSyllabusLessonDto(
    Guid Id,
    string Slug,
    string Title,
    string Summary,
    int Position);

public sealed record PublicSyllabusModuleDto(
    Guid Id,
    string Title,
    string Summary,
    int Position,
    IReadOnlyList<PublicSyllabusLessonDto> Lessons);

public sealed record PublicCourseDetailDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    IReadOnlyList<PublicSyllabusModuleDto> Modules,
    string? Program = null);

public interface IPublicCatalogRepository
{
    Task<PagedPublicCatalogResponse> SearchPublishedAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default);

    Task<PublicCourseDetailDto?> FindPublishedBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default);
}

public sealed class PublicCatalogHandler(IPublicCatalogRepository repository)
{
    public Task<PagedPublicCatalogResponse> SearchAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default)
    {
        var sanitized = new CatalogCoursesQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            string.IsNullOrWhiteSpace(query.TargetLanguage) ? null : query.TargetLanguage.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.InstructionLocale) ? null : query.InstructionLocale.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.LevelCode) ? null : query.LevelCode.Trim().ToUpperInvariant(),
            Math.Max(ContentPaginationDefaults.DefaultPage, query.Page),
            Math.Clamp(query.PageSize, 1, ContentPaginationDefaults.MaxPageSize),
            string.IsNullOrWhiteSpace(query.Program) ? null : query.Program.Trim());

        return repository.SearchPublishedAsync(sanitized, cancellationToken);
    }

    public async Task<Outcome<PublicCourseDetailDto>> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var normalized = slug.Trim().ToLowerInvariant();
        var course = await repository.FindPublishedBySlugAsync(normalized, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return course;
    }
}
