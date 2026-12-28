using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Cms;

public sealed class CmsRepository(
    ContentDbContext dbContext,
    CatalogCache cache) : ICmsRepository
{
    public async Task<(Lesson Lesson, CourseModule Module, Course Course)?> FindLessonWithContextAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var lesson = await dbContext.Lessons.FirstOrDefaultAsync(l => l.Id == lessonId, cancellationToken);
        if (lesson is null) return null;

        var module = await dbContext.Modules.FirstOrDefaultAsync(m => m.Id == lesson.ModuleId, cancellationToken);
        if (module is null) return null;

        var course = await dbContext.Courses.FirstOrDefaultAsync(c => c.Id == module.CourseId, cancellationToken);
        if (course is null) return null;

        return (lesson, module, course);
    }

    public async Task<(CourseModule Module, Course Course)?> FindModuleWithCourseAsync(
        Guid moduleId,
        CancellationToken cancellationToken = default)
    {
        var module = await dbContext.Modules.FirstOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null) return null;

        var course = await dbContext.Courses.FirstOrDefaultAsync(c => c.Id == module.CourseId, cancellationToken);
        if (course is null) return null;

        return (module, course);
    }

    public async Task<IReadOnlyList<Lesson>> GetModuleLessonsOrderedAsync(
        Guid moduleId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Lessons
            .Where(l => l.ModuleId == moduleId)
            .OrderBy(l => l.Position)
            .ThenBy(l => l.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> GetNextRevisionNumberAsync(Guid lessonId, CancellationToken cancellationToken = default)
    {
        var max = await dbContext.LessonRevisions
            .AsNoTracking()
            .Where(r => r.LessonId == lessonId)
            .Select(r => (int?)r.RevisionNumber)
            .MaxAsync(cancellationToken);

        return (max ?? 0) + 1;
    }

    public Task AddRevisionAsync(LessonRevision revision, CancellationToken cancellationToken = default)
    {
        dbContext.LessonRevisions.Add(revision);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<LessonRevision>> GetLessonRevisionsAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.LessonRevisions
            .AsNoTracking()
            .Where(r => r.LessonId == lessonId)
            .OrderByDescending(r => r.RevisionNumber)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public Task<LessonRevision?> FindRevisionByIdAsync(
        Guid lessonId,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.LessonRevisions
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.LessonId == lessonId && r.Id == revisionId, cancellationToken);
    }

    public Task<bool> IsPersistedAsync(Guid assetId, CancellationToken ct) =>
        dbContext.MediaAssets.AsNoTracking().AnyAsync(a => a.Id == assetId, ct);

    public async Task<bool> IsReferencedAsync(string url, CancellationToken ct) =>
        await dbContext.Lessons.AnyAsync(l => l.ContentJson != null && l.ContentJson.Contains(url), ct) ||
        await dbContext.LessonRevisions.AnyAsync(r => r.ContentJson != null && r.ContentJson.Contains(url), ct) ||
        await dbContext.Courses.AnyAsync(c => c.CoverUrl == url, ct);

    public Task AddMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default)
    {
        dbContext.MediaAssets.Add(asset);
        return Task.CompletedTask;
    }

    public Task<MediaAsset?> FindMediaAssetByIdAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        return dbContext.MediaAssets.FirstOrDefaultAsync(a => a.Id == assetId, cancellationToken);
    }

    public async Task<IReadOnlyList<MediaAsset>> FindMediaAssetsByIdsAsync(
        IReadOnlyCollection<Guid> assetIds,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.MediaAssets
            .AsNoTracking()
            .Where(a => assetIds.Contains(a.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<MediaAsset> Items, int TotalCount)> QueryMediaAssetsAsync(
        string? search,
        MediaAssetKind? kind,
        string? language,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.MediaAssets.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            q = q.Where(a =>
                a.FileName.ToUpper().Contains(term)
                || (a.AltText != null && a.AltText.ToUpper().Contains(term)));
        }

        if (kind.HasValue)
        {
            q = q.Where(a => a.Kind == kind.Value);
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            q = q.Where(a => a.Language == language);
        }

        var totalCount = await q.CountAsync(cancellationToken);
        var items = await q
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task RemoveMediaAssetAsync(MediaAsset asset, CancellationToken cancellationToken = default)
    {
        dbContext.MediaAssets.Remove(asset);
        return Task.CompletedTask;
    }

    public Task<Course?> FindCourseTreeByIdAsync(Guid courseId, CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);

    public Task<Course?> FindCourseTreeBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .SingleOrDefaultAsync(c => c.Slug == slug, cancellationToken);

    public Task AddCourseAsync(Course course, CancellationToken cancellationToken = default)
    {
        dbContext.Courses.Add(course);
        return Task.CompletedTask;
    }

    public Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default)
    {
        dbContext.Modules.Add(module);
        return Task.CompletedTask;
    }

    public Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default)
    {
        dbContext.Lessons.Add(lesson);
        return Task.CompletedTask;
    }

    public Task AddImportJobAsync(ContentImportJob job, CancellationToken cancellationToken = default)
    {
        dbContext.ContentImportJobs.Add(job);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ContentImportJob>> GetRecentImportJobsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ContentImportJobs
            .AsNoTracking()
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task AddIssueReportAsync(ContentIssueReport report, CancellationToken cancellationToken = default)
    {
        dbContext.ContentIssueReports.Add(report);
        return Task.CompletedTask;
    }

    public Task<ContentIssueReport?> FindIssueReportByIdAsync(Guid issueId, CancellationToken cancellationToken = default)
    {
        return dbContext.ContentIssueReports.FirstOrDefaultAsync(r => r.Id == issueId, cancellationToken);
    }

    public Task AddIssueAttachmentAsync(ContentIssueAttachment attachment, CancellationToken cancellationToken = default)
    {
        dbContext.ContentIssueAttachments.Add(attachment);
        return Task.CompletedTask;
    }

    public Task<ContentIssueAttachment?> FindIssueAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        return dbContext.ContentIssueAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);
    }

    public async Task<(IReadOnlyList<(ContentIssueReport Report, string LessonTitle, string CourseTitle)> Items, int TotalCount)> QueryIssueReportsAsync(
        ContentIssueStatus? status,
        string? targetLanguage,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.ContentIssueReports.AsNoTracking().AsQueryable();

        if (status.HasValue)
        {
            q = q.Where(r => r.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            q = q.Where(r => r.TargetLanguage == targetLanguage);
        }

        var totalCount = await q.CountAsync(cancellationToken);
        var reports = await q
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var lessonIds = reports.Select(r => r.LessonId).Distinct().ToArray();
        var lessonInfo = await (
            from l in dbContext.Lessons.AsNoTracking()
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where lessonIds.Contains(l.Id)
            select new { l.Id, LessonTitle = l.Title, CourseTitle = c.Title }
        ).ToDictionaryAsync(x => x.Id, cancellationToken);

        var joined = reports.Select(r =>
        {
            var info = lessonInfo.GetValueOrDefault(r.LessonId);
            return (r, info?.LessonTitle ?? "(deleted lesson)", info?.CourseTitle ?? string.Empty);
        }).ToArray();

        return (joined, totalCount);
    }

    public async Task<ContentHealthSummaryDto> ComputeContentHealthAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var courses = await dbContext.Courses
            .AsNoTracking()
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            courses = courses
                .Where(c => string.Equals(c.TargetLanguage.Value, targetLanguage, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var allLessons = courses
            .SelectMany(c => c.Modules.SelectMany(m => m.Lessons.Select(l => (Course: c, Lesson: l))))
            .ToList();

        var attentionItems = new List<ContentHealthIssueItemDto>();
        foreach (var (course, lesson) in allLessons)
        {
            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(lesson.Summary)) missing.Add("summary");
            if (string.IsNullOrWhiteSpace(lesson.ContentJson) && string.IsNullOrWhiteSpace(lesson.TheoryText))
            {
                missing.Add("content");
            }
            if (string.IsNullOrWhiteSpace(lesson.ContentJson) && string.IsNullOrWhiteSpace(lesson.ExamplesText))
            {
                missing.Add("examples");
            }

            if (missing.Count > 0)
            {
                attentionItems.Add(new ContentHealthIssueItemDto(
                    lesson.Id,
                    course.Id,
                    course.Title,
                    lesson.Title,
                    course.TargetLanguage.Value,
                    missing));
            }
        }

        var openIssuesQuery = dbContext.ContentIssueReports.AsNoTracking().Where(r => r.Status == ContentIssueStatus.Open);
        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            openIssuesQuery = openIssuesQuery.Where(r => r.TargetLanguage == targetLanguage);
        }
        var openIssues = await openIssuesQuery.CountAsync(cancellationToken);

        var mediaMissingA11y = await dbContext.MediaAssets
            .AsNoTracking()
            .CountAsync(a =>
                (a.Kind == MediaAssetKind.Image && (a.AltText == null || a.AltText == ""))
                || (a.Kind == MediaAssetKind.Audio && (a.TranscriptText == null || a.TranscriptText == "")),
                cancellationToken);

        return new ContentHealthSummaryDto(
            TargetLanguage: targetLanguage,
            TotalCourses: courses.Count,
            TotalLessons: allLessons.Count,
            DraftLessons: allLessons.Count(x => x.Lesson.Status == PublicationStatus.Draft),
            InReviewLessons: allLessons.Count(x => x.Lesson.ReviewStatus == LessonReviewStatus.InReview),
            ApprovedLessons: allLessons.Count(x => x.Lesson.ReviewStatus == LessonReviewStatus.Approved),
            PublishedLessons: allLessons.Count(x => x.Lesson.Status == PublicationStatus.Published),
            LessonsWithHandbookBlocks: allLessons.Count(x => !string.IsNullOrWhiteSpace(x.Lesson.ContentJson)),
            LessonsMissingContent: attentionItems.Count,
            OpenIssueReports: openIssues,
            MediaAssetsMissingAltOrTranscript: mediaMissingA11y,
            AttentionItems: attentionItems.Take(25).ToArray());
    }

    public async Task<IReadOnlyList<CustomBlockTemplate>> GetCustomBlockTemplatesAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.CustomBlockTemplates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(targetLanguage))
        {
            var lang = targetLanguage.Trim().ToLowerInvariant();
            q = q.Where(t => t.TargetLanguage == null || t.TargetLanguage == lang);
        }

        return await q.OrderByDescending(t => t.UpdatedAtUtc).ToListAsync(cancellationToken);
    }

    public Task<CustomBlockTemplate?> FindCustomBlockTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.CustomBlockTemplates.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task AddCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default)
    {
        dbContext.CustomBlockTemplates.Add(template);
        return Task.CompletedTask;
    }

    public Task RemoveCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default)
    {
        dbContext.CustomBlockTemplates.Remove(template);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException sql &&
            LangLab.BuildingBlocks.Infrastructure.Persistence.SqlServerErrors.IsUniqueViolation(sql.Number) &&
            ex.Entries.Any(e => e.Entity is LessonRevision or Lesson or CourseModule or Course))
        {
            throw new DbUpdateConcurrencyException("Another editor saved the same content.", ex);
        }
    }

    public async Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default)
    {
        await cache.InvalidateAsync();
    }
}
