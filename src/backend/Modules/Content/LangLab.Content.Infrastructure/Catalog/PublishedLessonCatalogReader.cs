using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Catalog;

public sealed class PublishedLessonCatalogReader(ContentDbContext dbContext) : IPublishedLessonCatalogReader
{
    private const int DefaultLessonMinutes = 8;

    public async Task<IReadOnlyList<PublishedLessonRefDto>> GetPublishedLessonsAsync(
        string targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant());

        var rows = await (
            from course in dbContext.Courses.AsNoTracking()
            where course.Status == PublicationStatus.Published && course.TargetLanguage == lang
            join module in dbContext.Modules.AsNoTracking() on course.Id equals module.CourseId
            where module.Status == PublicationStatus.Published
            join lesson in dbContext.Lessons.AsNoTracking() on module.Id equals lesson.ModuleId
            where lesson.Status == PublicationStatus.Published
            orderby course.LevelCode, module.Position, lesson.Position, course.Id, lesson.Id
            select new PublishedLessonRefDto(
                lesson.Id,
                course.Id,
                course.Slug,
                course.Title,
                lesson.Title,
                course.LevelCode,
                DefaultLessonMinutes)
        ).ToListAsync(cancellationToken);

        return rows;
    }
}
