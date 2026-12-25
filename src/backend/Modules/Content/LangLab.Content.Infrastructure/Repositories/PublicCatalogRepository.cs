using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Catalog;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class PublicCatalogRepository(
    ContentDbContext dbContext,
    CatalogCache cache) : IPublicCatalogRepository, ILessonPlayerRepository, IPublishedProgramReader
{
    public Task<string[]> GetPublishedProgramsAsync(CancellationToken cancellationToken, string? locale = null)
    {
        var normalizedLocale = string.IsNullOrWhiteSpace(locale) ? null : locale.Trim().ToLowerInvariant();
        var cacheKey = $"published-programs:{normalizedLocale ?? "default"}";
        return cache.ReadAsync<string[]>(cacheKey, async ct =>
        {
            var rows = await dbContext.Courses.AsNoTracking()
                .Where(course => course.Status == PublicationStatus.Published &&
                    course.Program != null && course.Program.Trim() != "")
                .Select(course => new { course.Id, Program = course.Program! })
                .ToListAsync(ct);

            if (rows.Count == 0)
            {
                return [];
            }

            if (string.IsNullOrWhiteSpace(normalizedLocale))
            {
                return rows.Select(r => r.Program)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(program => program)
                    .ToArray();
            }

            var locMap = await FindLocalizedTextsAsync(rows.Select(r => r.Id).ToArray(), normalizedLocale, ct);
            return rows.Select(r =>
                    locMap.TryGetValue(("Course", r.Id, "program"), out var localized) && !string.IsNullOrWhiteSpace(localized)
                        ? localized
                        : r.Program)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(program => program)
                .ToArray();
        }, cancellationToken);
    }

    public async Task<PagedPublicCatalogResponse> SearchPublishedAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default)
    {
        // Avoid unbounded RAM cache explosion from arbitrary anonymous free-text search terms.
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            return await ExecuteSearchPublishedAsync(query, cancellationToken);
        }

        var cacheKey = "list:" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(query)));

        return await cache.ReadAsync(
            cacheKey,
            async ct => await ExecuteSearchPublishedAsync(query, ct),
            cancellationToken);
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
            q = q.Where(c =>
                (c.Program != null && c.Program.ToUpper() == prog) ||
                dbContext.LocalizedTexts.Any(lt =>
                    lt.EntityType == "Course" &&
                    lt.EntityId == c.Id &&
                    lt.Field == "program" &&
                    lt.Value.ToUpper() == prog));
        }

        var totalCount = await q.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var skip = (int)Math.Min(int.MaxValue, ((long)query.Page - 1) * query.PageSize);

        // SQL projection avoids pulling large lesson TheoryText/ContentJson blobs into memory.
        var rows = await q
            .OrderBy(c => c.LevelCode)
            .ThenBy(c => c.Title)
            .ThenBy(c => c.Id)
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
                ModulesCount = c.Modules.Count(m => m.Status == PublicationStatus.Published &&
                    m.Lessons.Any(l => l.Status == PublicationStatus.Published)),
                LessonsCount = c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .SelectMany(m => m.Lessons)
                    .Count(l => l.Status == PublicationStatus.Published)
            })
            .ToListAsync(ct);

        var courseIds = rows.Select(r => r.Id).ToArray();
        var locMap = !string.IsNullOrWhiteSpace(query.Locale) && courseIds.Length > 0
            ? await FindLocalizedTextsAsync(courseIds, query.Locale, ct)
            : new Dictionary<(string EntityType, Guid EntityId, string Field), string>();

        string ResolveCourse(Guid id, string field, string fallback) =>
            locMap.TryGetValue(("Course", id, field), out var val) && !string.IsNullOrWhiteSpace(val) ? val : fallback;

        var items = rows.Select(c => new PublicCourseCardDto(
            c.Id,
            c.Slug,
            c.TargetLanguage.Value,
            c.InstructionLocale,
            c.LevelScale,
            c.LevelCode,
            ResolveCourse(c.Id, "title", c.Title),
            ResolveCourse(c.Id, "summary", c.Summary),
            c.CoverUrl,
            c.ModulesCount,
            c.LessonsCount,
            c.Program is null ? null : ResolveCourse(c.Id, "program", c.Program))).ToArray();

        return new PagedPublicCatalogResponse(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public async Task<PublicCourseDetailDto?> FindPublishedBySlugAsync(
        string slug,
        string? locale = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedLocale = string.IsNullOrWhiteSpace(locale) ? null : locale.Trim().ToLowerInvariant();
        var cacheKey = $"slug:{slug.Length}:{slug}:{normalizedLocale}";

        return await cache.ReadAsync(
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

                IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string> locMap =
                    new Dictionary<(string EntityType, Guid EntityId, string Field), string>();
                if (normalizedLocale is not null)
                {
                    var ids = new List<Guid> { course.Id };
                    foreach (var m in course.Modules.Where(x => x.Status == PublicationStatus.Published))
                    {
                        ids.Add(m.Id);
                        ids.AddRange(m.Lessons.Where(l => l.Status == PublicationStatus.Published).Select(l => l.Id));
                    }

                    locMap = await FindLocalizedTextsAsync(ids, normalizedLocale, ct);
                }

                string Resolve(string entityType, Guid id, string field, string fallback) =>
                    locMap.TryGetValue((entityType, id, field), out var val) && !string.IsNullOrWhiteSpace(val) ? val : fallback;

                var modules = course.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .OrderBy(m => m.Position)
                    .ThenBy(m => m.Id)
                    .Select(m => new PublicSyllabusModuleDto(
                        m.Id,
                        Resolve("Module", m.Id, "title", m.Title),
                        Resolve("Module", m.Id, "summary", m.Summary),
                        m.Position,
                        m.Lessons
                            .Where(l => l.Status == PublicationStatus.Published)
                            .OrderBy(l => l.Position)
                            .ThenBy(l => l.Id)
                            .Select(l => new PublicSyllabusLessonDto(
                                l.Id,
                                l.Slug,
                                Resolve("Lesson", l.Id, "title", l.Title),
                                Resolve("Lesson", l.Id, "summary", l.Summary),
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
                    Resolve("Course", course.Id, "title", course.Title),
                    Resolve("Course", course.Id, "summary", course.Summary),
                    course.CoverUrl,
                    modules,
                    course.Program is null ? null : Resolve("Course", course.Id, "program", course.Program));
            },
            cancellationToken);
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
                  module.CourseId == courseId &&
                  module.Status == PublicationStatus.Published &&
                  lesson.Status == PublicationStatus.Published
            select progress.LessonId).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string>> FindLocalizedTextsAsync(
        IReadOnlyCollection<Guid> entityIds,
        string locale,
        CancellationToken cancellationToken = default)
    {
        if (entityIds.Count == 0 || string.IsNullOrWhiteSpace(locale))
        {
            return new Dictionary<(string EntityType, Guid EntityId, string Field), string>();
        }

        var normalizedLocale = locale.Trim().ToLowerInvariant();
        var rows = await dbContext.LocalizedTexts
            .AsNoTracking()
            .Where(t => t.Locale == normalizedLocale && entityIds.Contains(t.EntityId))
            .Select(t => new { t.EntityType, t.EntityId, t.Field, t.Value })
            .ToListAsync(cancellationToken);

        var map = new Dictionary<(string EntityType, Guid EntityId, string Field), string>(rows.Count);
        foreach (var row in rows)
        {
            map[(row.EntityType, row.EntityId, row.Field)] = row.Value;
        }

        return map;
    }
}
