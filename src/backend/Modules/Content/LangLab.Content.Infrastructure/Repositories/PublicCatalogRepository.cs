using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class PublicCatalogRepository(
    ContentDbContext dbContext,
    HybridCache cache) : IPublicCatalogRepository, ILessonPlayerRepository
{
    private static readonly HybridCacheEntryOptions CatalogCacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromMinutes(2)
    };

    public async Task<PagedPublicCatalogResponse> SearchPublishedAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default)
    {
        // Avoid unbounded RAM cache explosion from arbitrary anonymous free-text search terms.
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            return await ExecuteSearchPublishedAsync(query, cancellationToken);
        }

        var cacheKey = $"langlab:content:catalog:list:{query.TargetLanguage ?? ""}:{query.InstructionLocale ?? ""}:{query.LevelCode ?? ""}:{query.Program ?? ""}:{query.Page}:{query.PageSize}";

        return await cache.GetOrCreateAsync(
            cacheKey,
            async ct => await ExecuteSearchPublishedAsync(query, ct),
            CatalogCacheOptions,
            tags: [ContentCacheKeys.CatalogTag],
            cancellationToken: cancellationToken);
    }

    private async Task<PagedPublicCatalogResponse> ExecuteSearchPublishedAsync(
        CatalogCoursesQuery query,
        CancellationToken ct)
    {
        var q = dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Status == PublicationStatus.Published);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToUpperInvariant();
            q = q.Where(c =>
                c.Title.ToUpper().Contains(term) ||
                c.Summary.ToUpper().Contains(term) ||
                c.Slug.ToUpper().Contains(term) ||
                (c.Program != null && c.Program.ToUpper().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.TargetLanguage))
        {
            var lang = LanguageCode.FromTrusted(query.TargetLanguage);
            q = q.Where(c => c.TargetLanguage == lang);
        }

        if (!string.IsNullOrWhiteSpace(query.InstructionLocale))
        {
            q = q.Where(c => c.InstructionLocale == query.InstructionLocale);
        }

        if (!string.IsNullOrWhiteSpace(query.LevelCode))
        {
            q = q.Where(c => c.LevelCode == query.LevelCode);
        }

        if (!string.IsNullOrWhiteSpace(query.Program))
        {
            var prog = query.Program.ToUpperInvariant();
            q = q.Where(c => c.Program != null && c.Program.ToUpper() == prog);
        }

        var totalCount = await q.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var skip = (query.Page - 1) * query.PageSize;

        // SQL projection avoids pulling large lesson TheoryText/ContentJson blobs into memory.
        var rows = await q
            .OrderBy(c => c.LevelCode)
            .ThenBy(c => c.Title)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.TargetLanguage,
                c.InstructionLocale,
                c.LevelScale,
                c.LevelCode,
                c.Title,
                c.Summary,
                c.CoverUrl,
                c.Program,
                ModulesCount = c.Modules.Count(m => m.Status == PublicationStatus.Published),
                LessonsCount = c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .SelectMany(m => m.Lessons)
                    .Count(l => l.Status == PublicationStatus.Published)
            })
            .ToListAsync(ct);

        var items = rows.Select(c => new PublicCourseCardDto(
            c.Id,
            c.Slug,
            c.TargetLanguage.Value,
            c.InstructionLocale,
            c.LevelScale,
            c.LevelCode,
            c.Title,
            c.Summary,
            c.CoverUrl,
            c.ModulesCount,
            c.LessonsCount,
            c.Program)).ToArray();

        return new PagedPublicCatalogResponse(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public async Task<PublicCourseDetailDto?> FindPublishedBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"langlab:content:catalog:slug:{slug}";

        return await cache.GetOrCreateAsync(
            cacheKey,
            async ct =>
            {
                var course = await dbContext.Courses
                    .AsNoTracking()
                    .Where(c => c.Slug == slug && c.Status == PublicationStatus.Published)
                    .Include(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
                        .ThenInclude(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
                    .SingleOrDefaultAsync(ct);

                if (course is null)
                {
                    return null;
                }

                var modules = course.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .OrderBy(m => m.Position)
                    .Select(m => new PublicSyllabusModuleDto(
                        m.Id,
                        m.Title,
                        m.Summary,
                        m.Position,
                        m.Lessons
                            .Where(l => l.Status == PublicationStatus.Published)
                            .OrderBy(l => l.Position)
                            .Select(l => new PublicSyllabusLessonDto(
                                l.Id,
                                l.Slug,
                                l.Title,
                                l.Summary,
                                l.Position))
                            .ToArray()))
                    .Where(m => m.Lessons.Count > 0)
                    .ToArray();

                return new PublicCourseDetailDto(
                    course.Id,
                    course.Slug,
                    course.TargetLanguage.Value,
                    course.InstructionLocale,
                    course.LevelScale,
                    course.LevelCode,
                    course.Title,
                    course.Summary,
                    course.CoverUrl,
                    modules,
                    course.Program);
            },
            CatalogCacheOptions,
            tags: [ContentCacheKeys.CatalogTag],
            cancellationToken: cancellationToken);
    }

    public async Task<Domain.Entities.Course?> FindPublishedCourseContainingLessonAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var courseId = await (
            from lesson in dbContext.Lessons.AsNoTracking()
            join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
            join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
            where lesson.Id == lessonId &&
                  lesson.Status == PublicationStatus.Published &&
                  module.Status == PublicationStatus.Published &&
                  course.Status == PublicationStatus.Published
            select (Guid?)course.Id).SingleOrDefaultAsync(cancellationToken);

        if (!courseId.HasValue)
        {
            return null;
        }

        return await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId.Value && c.Status == PublicationStatus.Published)
            .Include(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
                .ThenInclude(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<Domain.Entities.Course?> FindPublishedCourseBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Slug == slug && c.Status == PublicationStatus.Published)
            .Include(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
                .ThenInclude(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<Domain.Entities.LessonProgress?> FindLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        dbContext.LessonProgresses
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> FindCompletedLessonIdsForCourseAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from progress in dbContext.LessonProgresses.AsNoTracking()
            join lesson in dbContext.Lessons.AsNoTracking() on progress.LessonId equals lesson.Id
            join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
            where progress.UserId == userId &&
                  progress.IsCompleted &&
                  module.CourseId == courseId
            select progress.LessonId).ToListAsync(cancellationToken);
    }

    public async Task<Domain.Entities.LessonProgress> UpsertLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        bool resetTrainer = false,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.LessonProgresses
            .SingleOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, cancellationToken);

        if (existing is null)
        {
            var created = Domain.Entities.LessonProgress.Create(
                userId,
                lessonId,
                progressPercent,
                isCompleted,
                stateJson,
                nowUtc,
                lastSectionId);
            dbContext.LessonProgresses.Add(created);
            await dbContext.SaveChangesAsync(cancellationToken);
            return created;
        }

        existing.Update(progressPercent, isCompleted, stateJson, nowUtc, lastSectionId, resetTrainer: resetTrainer);
        await dbContext.SaveChangesAsync(cancellationToken);
        return existing;
    }
}
