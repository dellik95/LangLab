using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Languages;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.AdminCourses;

public static class ContentPaginationDefaults
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

public sealed record AdminCoursesQuery(
    string? Search = null,
    string? TargetLanguage = null,
    string? LevelCode = null,
    PublicationStatus? Status = null,
    int Page = ContentPaginationDefaults.DefaultPage,
    int PageSize = ContentPaginationDefaults.DefaultPageSize,
    string? Program = null);

public sealed record AdminCourseSummaryDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    PublicationStatus Status,
    int Version,
    int ModuleCount,
    int LessonCount,
    DateTimeOffset CreatedAtUtc,
    string? Program = null);

public sealed record AdminLessonDetailDto(
    Guid Id,
    Guid ModuleId,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    PublicationStatus Status,
    int Version,
    string? ContentJson = null,
    LessonReviewStatus ReviewStatus = LessonReviewStatus.Draft,
    string? ReviewComment = null,
    bool IsDemoPreview = false);

public sealed record AdminModuleDetailDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Summary,
    int Position,
    PublicationStatus Status,
    int Version,
    IReadOnlyList<AdminLessonDetailDto> Lessons);

public sealed record AdminCourseDetailDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    PublicationStatus Status,
    int Version,
    IReadOnlyList<AdminModuleDetailDto> Modules,
    string? Program = null);

public sealed record PagedCoursesResponse(
    IReadOnlyList<AdminCourseSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record CreateCourseRequest(
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl = null,
    string? Program = null);

public sealed record UpdateCourseRequest(
    string Title,
    string Summary,
    string LevelScale,
    string LevelCode,
    string InstructionLocale,
    string? CoverUrl,
    int ExpectedVersion,
    string? Program = null);

public sealed record ChangeCourseStatusRequest(PublicationStatus TargetStatus, int ExpectedVersion);

public interface IAdminContentRepository
{
    Task<PagedCoursesResponse> SearchCoursesAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseWithTreeAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseByIdAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<bool> CourseSlugExistsAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> HasPublishedVisibleLessonAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task<CourseModule?> FindModuleWithLessonsAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseModule>> GetCourseModulesOrderedAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task RemoveModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task ReorderModulesAsync(IReadOnlyList<CourseModule> orderedModules, CancellationToken cancellationToken = default);
    Task<Lesson?> FindLessonByIdAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<bool> LessonSlugExistsInModuleAsync(Guid moduleId, string slug, Guid? excludeLessonId, CancellationToken cancellationToken = default);
    Task<int> GetNextLessonPositionAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task RemoveLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task<AdminLessonPreviewDto?> FindLessonPreviewAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task MarkImportManuallyEditedAsync(Guid targetId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default);
}

public sealed class AdminCoursesHandler(
    IAdminContentRepository repository,
    TargetLanguageValidator languageValidator)
{
    public Task<PagedCoursesResponse> SearchAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default)
    {
        var sanitized = new AdminCoursesQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            string.IsNullOrWhiteSpace(query.TargetLanguage) ? null : query.TargetLanguage.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.LevelCode) ? null : query.LevelCode.Trim().ToUpperInvariant(),
            query.Status,
            Math.Max(ContentPaginationDefaults.DefaultPage, query.Page),
            Math.Clamp(query.PageSize, 1, ContentPaginationDefaults.MaxPageSize),
            string.IsNullOrWhiteSpace(query.Program) ? null : query.Program.Trim());

        return repository.SearchCoursesAsync(sanitized, cancellationToken);
    }

    public async Task<Outcome<AdminCourseDetailDto>> GetByIdAsync(Guid courseId, CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return MapDetail(course);
    }

    public async Task<Outcome<AdminCourseDetailDto>> CreateAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        var slugOutcome = Slug.Create(request.Slug);
        if (slugOutcome.Value is DomainFailure slugFailure)
        {
            return slugFailure;
        }

        var levelOutcome = Level.Create(request.LevelScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var instructionLocale = NormalizeInstructionLocale(request.InstructionLocale);
        if (instructionLocale is null)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.InstructionLocale,
                "Instruction locale must be 'uk' or 'en'.");
        }

        var slug = (Slug)slugOutcome.Value!;
        if (await repository.CourseSlugExistsAsync(slug.Value, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseDuplicateSlug,
                $"Course with slug '{slug.Value}' already exists.");
        }

        var langProfile = (Contracts.LanguageProfileDto)langOutcome.Value!;
        var level = (Level)levelOutcome.Value!;

        var courseOutcome = Course.Create(
            slug,
            LanguageCode.FromTrusted(langProfile.Code),
            instructionLocale,
            level,
            request.Title,
            request.Summary,
            request.CoverUrl,
            request.Program);

        if (courseOutcome.Value is DomainFailure createFailure)
        {
            return createFailure;
        }

        var course = (Course)courseOutcome.Value!;
        await repository.AddCourseAsync(course, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapDetail(course);
    }

    public async Task<Outcome<AdminCourseDetailDto>> UpdateAsync(
        Guid courseId,
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var levelOutcome = Level.Create(request.LevelScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var instructionLocale = NormalizeInstructionLocale(request.InstructionLocale);
        if (instructionLocale is null)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.InstructionLocale,
                "Instruction locale must be 'uk' or 'en'.");
        }

        var updateOutcome = course.UpdateMetadata(
            request.Title,
            request.Summary,
            (Level)levelOutcome.Value!,
            instructionLocale,
            request.CoverUrl,
            request.ExpectedVersion,
            request.Program);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return MapDetail(course);
    }

    public async Task<Outcome<AdminCourseDetailDto>> ChangeStatusAsync(
        Guid courseId,
        ChangeCourseStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var hasVisibleLesson = request.TargetStatus == PublicationStatus.Published &&
            await repository.HasPublishedVisibleLessonAsync(courseId, cancellationToken);

        CommandOutcome statusOutcome = request.TargetStatus switch
        {
            PublicationStatus.Published => course.Publish(hasVisibleLesson, request.ExpectedVersion),
            PublicationStatus.Archived => course.Archive(request.ExpectedVersion),
            PublicationStatus.Draft => course.MoveToDraft(request.ExpectedVersion),
            _ => (DomainFailure)ValidationFailure.ForField(FieldNames.TargetStatus, "Unsupported publication status.")
        };

        if (statusOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return MapDetail(course);
    }

    public static AdminCourseDetailDto MapDetail(Course course) =>
        new(
            course.Id,
            course.Slug,
            course.TargetLanguage.Value,
            course.InstructionLocale,
            course.LevelScale,
            course.LevelCode,
            course.Title,
            course.Summary,
            course.CoverUrl,
            course.Status,
            course.Version,
            course.Modules
                .OrderBy(m => m.Position)
                .Select(m => new AdminModuleDetailDto(
                    m.Id,
                    m.CourseId,
                    m.Title,
                    m.Summary,
                    m.Position,
                    m.Status,
                    m.Version,
                    m.Lessons
                        .OrderBy(l => l.Position)
                        .Select(l => new AdminLessonDetailDto(
                            l.Id,
                            l.ModuleId,
                            l.Slug,
                            l.Title,
                            l.Summary,
                            l.TheoryText,
                            l.ExamplesText,
                            l.Position,
                            l.Status,
                            l.Version,
                            l.ContentJson,
                            l.ReviewStatus,
                            l.ReviewComment,
                            l.IsDemoPreview))
                        .ToArray()))
                .ToArray(),
            course.Program);

    private static string? NormalizeInstructionLocale(string? value)
    {
        if (string.Equals(value?.Trim(), DefaultLocales.Ukrainian, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultLocales.Ukrainian;
        }

        if (string.Equals(value?.Trim(), DefaultLocales.English, StringComparison.OrdinalIgnoreCase))
        {
            return DefaultLocales.English;
        }

        return null;
    }
}
