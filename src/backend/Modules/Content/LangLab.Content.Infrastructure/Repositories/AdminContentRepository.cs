using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class AdminContentRepository(
    ContentDbContext dbContext,
    CatalogCache cache) : IAdminContentRepository
{
    public async Task<PagedCoursesResponse> SearchCoursesAsync(
        AdminCoursesQuery query,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.Courses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.ToUpperInvariant();
            q = q.Where(c =>
                c.Title.ToUpper().Contains(term) ||
                c.Slug.ToUpper().Contains(term) ||
                c.Summary.ToUpper().Contains(term) ||
                (c.Program != null && c.Program.ToUpper().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.TargetLanguage))
        {
            var lang = LanguageCode.FromTrusted(query.TargetLanguage);
            q = q.Where(c => c.TargetLanguage == lang);
        }

        if (!string.IsNullOrWhiteSpace(query.LevelCode))
        {
            q = q.Where(c => c.LevelCode == query.LevelCode);
        }

        if (query.Status.HasValue)
        {
            q = q.Where(c => c.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Program))
        {
            var prog = query.Program.ToUpperInvariant();
            q = q.Where(c => c.Program != null && c.Program.ToUpper() == prog);
        }

        var totalCount = await q.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var skip = (int)Math.Min(int.MaxValue, ((long)query.Page - 1) * query.PageSize);

        var items = await q
            .OrderByDescending(c => c.CreatedAtUtc)
            .ThenBy(c => c.Title)
            .ThenBy(c => c.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(c => new AdminCourseSummaryDto(
                c.Id, c.Slug, c.TargetLanguage.Value, c.InstructionLocale, c.LevelScale, c.LevelCode,
                c.Title, c.Summary, c.CoverUrl, c.Status, c.Version,
                c.Modules.Count, c.Modules.SelectMany(m => m.Lessons).Count(),
                c.CreatedAtUtc, c.Program))
            .ToArrayAsync(cancellationToken);

        return new PagedCoursesResponse(items, query.Page, query.PageSize, totalCount, totalPages);
    }

    public Task<Course?> FindCourseWithTreeAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);

    public Task<Course?> FindCourseByIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        dbContext.Courses.SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);

    public Task<bool> CourseSlugExistsAsync(string slug, CancellationToken cancellationToken = default) =>
        dbContext.Courses.AsNoTracking().AnyAsync(c => c.Slug == slug, cancellationToken);

    public Task<bool> HasPublishedVisibleLessonAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        dbContext.Modules
            .AsNoTracking()
            .Where(m => m.CourseId == courseId && m.Status == Domain.Enums.PublicationStatus.Published)
            .AnyAsync(
                m => m.Lessons.Any(l => l.Status == Domain.Enums.PublicationStatus.Published),
                cancellationToken);

    public Task AddCourseAsync(Course course, CancellationToken cancellationToken = default)
    {
        dbContext.Courses.Add(course);
        return Task.CompletedTask;
    }

    public Task<CourseModule?> FindModuleWithLessonsAsync(Guid moduleId, CancellationToken cancellationToken = default) =>
        dbContext.Modules
            .Include(m => m.Lessons)
            .SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);

    public async Task<IReadOnlyList<CourseModule>> GetCourseModulesOrderedAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        await dbContext.Modules
            .Where(m => m.CourseId == courseId)
            .OrderBy(m => m.Position)
            .ToListAsync(cancellationToken);

    public Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
    {
        dbContext.Modules.Add(module);
        return Task.CompletedTask;
    }

    public async Task RemoveModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
    {
        var lessonIds = module.Lessons.Select(l => l.Id).ToArray();
        if (module.Status != PublicationStatus.Draft ||
            module.Lessons.Any(l => l.Status != PublicationStatus.Draft || l.PublishedRevisionId.HasValue) ||
            await HasLessonHistoryAsync(lessonIds, cancellationToken))
        {
            module.Archive();
            return;
        }

        dbContext.Modules.Remove(module);
    }

    public async Task ReorderModulesAsync(
        IReadOnlyList<CourseModule> orderedModules,
        CancellationToken cancellationToken = default)
    {
        if (orderedModules.Count == 0)
        {
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var reserved = orderedModules.Select(m => m.Position).ToHashSet();
            reserved.UnionWith(Enumerable.Range(1, orderedModules.Count));
            var temporary = ContentLimits.InitialPosition;
            foreach (var module in orderedModules)
            {
                while (!reserved.Add(temporary)) temporary = checked(temporary + 1);
                module.SetPosition(temporary);
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            for (var i = 0; i < orderedModules.Count; i++)
            {
                orderedModules[i].SetPosition(i + 1);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    public Task<Lesson?> FindLessonByIdAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        dbContext.Lessons.SingleOrDefaultAsync(l => l.Id == lessonId, cancellationToken);

    public Task<bool> LessonSlugExistsInModuleAsync(
        Guid moduleId,
        string slug,
        Guid? excludeLessonId,
        CancellationToken cancellationToken = default) =>
        dbContext.Lessons.AsNoTracking().AnyAsync(
            l => l.ModuleId == moduleId && l.Slug == slug && (!excludeLessonId.HasValue || l.Id != excludeLessonId.Value),
            cancellationToken);

    public async Task<int> GetNextLessonPositionAsync(Guid moduleId, CancellationToken cancellationToken = default)
    {
        var max = await dbContext.Lessons
            .AsNoTracking()
            .Where(l => l.ModuleId == moduleId)
            .Select(l => (int?)l.Position)
            .MaxAsync(cancellationToken);

        return (max ?? 0) + 1;
    }

    public Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
    {
        dbContext.Lessons.Add(lesson);
        return Task.CompletedTask;
    }

    private Task<bool> HasLessonHistoryAsync(Guid[] ids, CancellationToken ct) =>
        dbContext.Lessons.AnyAsync(l => ids.Contains(l.Id) && (
            dbContext.LessonProgresses.Any(p => p.LessonId == l.Id) ||
            dbContext.LearningActivities.Any(a => a.LessonId == l.Id) ||
            dbContext.LessonRevisions.Any(r => r.LessonId == l.Id) ||
            dbContext.ExerciseSessions.Any(s => s.LessonId == l.Id) ||
            dbContext.ContentIssueReports.Any(i => i.LessonId == l.Id)), ct);

    public async Task RemoveLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
    {
        if (lesson.Status != PublicationStatus.Draft
            || lesson.PublishedRevisionId.HasValue
            || await HasLessonHistoryAsync([lesson.Id], cancellationToken))
            lesson.Archive();
        else
            dbContext.Lessons.Remove(lesson);
    }

    public async Task<AdminLessonPreviewDto?> FindLessonPreviewAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var query = from lesson in dbContext.Lessons.AsNoTracking()
                    join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
                    join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
                    where lesson.Id == lessonId
                    select new AdminLessonPreviewDto(
                        lesson.Id,
                        course.Id,
                        course.Slug,
                        course.Title,
                        course.TargetLanguage.Value,
                        module.Id,
                        module.Title,
                        lesson.Slug,
                        lesson.Title,
                        lesson.Summary,
                        lesson.TheoryText,
                        lesson.ExamplesText,
                        lesson.Status,
                        lesson.Version,
                        lesson.ContentJson);

        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task MarkImportManuallyEditedAsync(Guid targetId, CancellationToken cancellationToken = default)
    {
        var importMap = await dbContext.ImportMaps
            .SingleOrDefaultAsync(m => m.TargetId == targetId, cancellationToken);
        importMap?.MarkManuallyEdited();
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public ValueTask InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default) =>
        cache.InvalidateAsync();

    Task IAdminContentRepository.InvalidateCatalogCacheAsync(CancellationToken cancellationToken) =>
        InvalidateCatalogCacheAsync(cancellationToken).AsTask();
}
