using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.ContentImporter;

public sealed class EfContentImportRepository(ContentDbContext dbContext) : IContentImportRepository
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

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
