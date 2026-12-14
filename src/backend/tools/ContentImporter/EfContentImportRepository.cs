using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.ContentImporter;

public sealed class EfContentImportRepository(ContentDbContext dbContext,
    LangLab.Content.Infrastructure.Languages.CatalogCache catalog) : IContentImportRepository
{
    public Task<ImportMap?> FindImportMapAsync(string sourceKey, CancellationToken cancellationToken = default) =>
        dbContext.ImportMaps.SingleOrDefaultAsync(m => m.SourceKey == sourceKey, cancellationToken);

    public Task<Course?> FindCourseBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        dbContext.Courses.SingleOrDefaultAsync(c => c.Slug == slug, cancellationToken);

    public Task<Course?> FindCourseByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Courses.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<CourseModule?> FindModuleByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Modules.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Lesson?> FindLessonByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Lessons.SingleOrDefaultAsync(l => l.Id == id, cancellationToken);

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

    public Task AddImportMapAsync(ImportMap map, CancellationToken cancellationToken = default)
    {
        dbContext.ImportMaps.Add(map);
        return Task.CompletedTask;
    }

    public async Task UpsertLocalizedTextAsync(
        string entityType,
        Guid entityId,
        string field,
        string locale,
        string value,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var normType = ContentTagLink.NormalizeEntityType(entityType);
        var normField = LocalizedText.NormalizeField(field);
        var normLocale = LocalizedText.NormalizeLocale(locale);
        var cleanValue = (value ?? string.Empty).Trim();

        var existing = await dbContext.LocalizedTexts.FirstOrDefaultAsync(
            t => t.EntityType == normType && t.EntityId == entityId && t.Field == normField && t.Locale == normLocale,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(cleanValue))
        {
            if (existing is not null)
            {
                dbContext.LocalizedTexts.Remove(existing);
            }

            return;
        }

        if (existing is null)
        {
            dbContext.LocalizedTexts.Add(LocalizedText.Create(normType, entityId, normField, normLocale, cleanValue, nowUtc));
        }
        else if (!string.Equals(existing.Value, cleanValue, StringComparison.Ordinal))
        {
            existing.UpdateValue(cleanValue, nowUtc);
        }
    }

    public async Task<IReadOnlyList<CourseModule>> FindModulesByCourseIdAsync(
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Modules.Where(m => m.CourseId == courseId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Lesson>> FindLessonsByCourseIdAsync(
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        await (
            from l in dbContext.Lessons
            join m in dbContext.Modules on l.ModuleId equals m.Id
            where m.CourseId == courseId
            select l).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ImportMap>> FindImportMapsByTargetIdsAsync(
        IReadOnlyCollection<Guid> targetIds,
        CancellationToken cancellationToken = default)
    {
        if (targetIds.Count == 0)
        {
            return new Dictionary<Guid, ImportMap>();
        }

        var maps = await dbContext.ImportMaps
            .Where(m => targetIds.Contains(m.TargetId))
            .ToListAsync(cancellationToken);

        return maps.GroupBy(m => m.TargetId).ToDictionary(g => g.Key, g => g.First());
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.SaveChangesAsync(cancellationToken) > 0) await catalog.InvalidateAsync();
    }
}
