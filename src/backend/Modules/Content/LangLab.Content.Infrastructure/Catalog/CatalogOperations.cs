using System.Runtime.CompilerServices;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Cms;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Infrastructure.Catalog;

public sealed class CatalogOperations(
    ContentDbContext contentDb,
    IUserSessionAccessor? userSession = null,
    IOptions<MediaOptions>? mediaOptions = null) : IPublicDemoReader, ICatalogStatistics, ILessonIndexSource
{
    public async Task<(int Courses, int Lessons)> GetCountsAsync(CancellationToken ct) =>
        (await contentDb.Courses.CountAsync(ct), await contentDb.Lessons.CountAsync(ct));

    public MediaStorageUsageSnapshot MeasureMediaStorage(CancellationToken ct)
    {
        var mediaDir = mediaOptions?.Value.LocalStoragePath ?? string.Empty;
        var (bytes, files) = MediaStorageUsage.Measure(mediaDir, ct);
        return new(bytes, files);
    }

    public IAsyncEnumerable<IndexableLesson> ReadLessonsForIndexAsync(CancellationToken ct) =>
        ReadIndexSourceAsync(null, ct);

    public IAsyncEnumerable<IndexableLesson> ReadCandidateLessonsAsync(Guid[] lessonIds, CancellationToken ct) =>
        ReadIndexSourceAsync(lessonIds, ct);

    private async IAsyncEnumerable<IndexableLesson> ReadIndexSourceAsync(
        Guid[]? lessonIds, [EnumeratorCancellation] CancellationToken ct)
    {
        var lessons = from course in contentDb.Courses.AsNoTracking()
                      from module in course.Modules
                      from lesson in module.Lessons
                      where lessonIds == null || lessonIds.Contains(lesson.Id)
                      orderby lesson.Id
                      select new { CourseId = course.Id, CourseTitle = course.Title, course.TargetLanguage,
                          course.InstructionLocale, course.LevelCode, lesson.Id, lesson.PublishedRevisionId,
                          Published = course.Status == PublicationStatus.Published && module.Status == PublicationStatus.Published
                              && lesson.Status == PublicationStatus.Published,
                          lesson.Title, lesson.Summary, lesson.TheoryText, lesson.ExamplesText, lesson.ContentJson };
        await foreach (var lesson in lessons.AsAsyncEnumerable().WithCancellation(ct))
        {
            yield return new(lesson.CourseId, lesson.Id, lesson.PublishedRevisionId, lesson.TargetLanguage.Value,
                lesson.InstructionLocale, lesson.LevelCode, lesson.Published, CourseAccess.IsFreeLevel(lesson.LevelCode) ? "Public" : "Premium",
                $"{lesson.CourseTitle}: {lesson.Title}", string.Join("\n", new[] {lesson.Title, lesson.Summary,
                    lesson.TheoryText, lesson.ExamplesText, lesson.ContentJson}.Where(t => !string.IsNullOrWhiteSpace(t))));
        }
    }

    public async Task<PublicLanguageDemoResponse?> GetDemoAsync(string code, CancellationToken ct, string? locale = null)
    {
        var normalized = NormalizeLanguageSlugOrCode(code);
        var languages = await contentDb.Languages.AsNoTracking().Where(l => l.IsEnabled).ToListAsync(ct);
        var language = languages.FirstOrDefault(l => string.Equals(l.Code.Value, normalized, StringComparison.OrdinalIgnoreCase));
        if (language is null)
        {
            return null;
        }

        var langCode = language.Code;
        var langCourses = await contentDb.Courses
            .AsNoTracking()
            .Where(c => c.Status == PublicationStatus.Published && c.TargetLanguage == langCode)
            .OrderBy(c => c.LevelCode).ThenBy(c => c.Id)
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Title,
                c.LevelCode,
                c.Summary,
                PublishedLessonsCount = c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .SelectMany(m => m.Lessons)
                    .Count(l => l.Status == PublicationStatus.Published)
            })
            .ToListAsync(ct);

        var baseLessonsQuery =
            from c in contentDb.Courses.AsNoTracking()
            where c.Status == PublicationStatus.Published && c.TargetLanguage == langCode
            from m in c.Modules
            where m.Status == PublicationStatus.Published
            from l in m.Lessons
            where l.Status == PublicationStatus.Published
            orderby c.LevelCode, c.Id, m.Position, m.Id, l.Position, l.Id
            select new
            {
                l.Id,
                CourseId = c.Id,
                CourseTitle = c.Title,
                c.InstructionLocale,
                c.LevelCode,
                l.Title,
                l.Summary,
                l.TheoryText,
                l.ExamplesText,
                l.ContentJson,
                l.IsDemoPreview
            };

        var picked = await baseLessonsQuery.FirstOrDefaultAsync(x => x.IsDemoPreview, ct)
            ?? await baseLessonsQuery.FirstOrDefaultAsync(x => x.ContentJson != null && x.ContentJson != "", ct)
            ?? await baseLessonsQuery.FirstOrDefaultAsync(ct);

        PublicDemoLessonDto? demoLesson = null;
        if (picked is not null)
        {
            var courseTitle = picked.CourseTitle;
            var lessonTitle = picked.Title;
            var lessonSummary = picked.Summary;

            var normalizedLocale = !string.IsNullOrWhiteSpace(locale)
                ? locale.Trim().ToLowerInvariant()
                : userSession?.Current.UiLocale;
            if (normalizedLocale is not null &&
                !string.Equals(normalizedLocale, picked.InstructionLocale, StringComparison.OrdinalIgnoreCase))
            {
                var ids = new[] { picked.CourseId, picked.Id };
                var locRows = await contentDb.LocalizedTexts
                    .AsNoTracking()
                    .Where(t => t.Locale == normalizedLocale && ids.Contains(t.EntityId))
                    .Select(t => new { t.EntityType, t.EntityId, t.Field, t.Value })
                    .ToListAsync(ct);

                var courseTitleLoc = locRows.FirstOrDefault(r => r.EntityType == "Course" && r.EntityId == picked.CourseId && r.Field == "title")?.Value;
                var lessonTitleLoc = locRows.FirstOrDefault(r => r.EntityType == "Lesson" && r.EntityId == picked.Id && r.Field == "title")?.Value;
                var lessonSummaryLoc = locRows.FirstOrDefault(r => r.EntityType == "Lesson" && r.EntityId == picked.Id && r.Field == "summary")?.Value;

                if (!string.IsNullOrWhiteSpace(courseTitleLoc)) courseTitle = courseTitleLoc;
                if (!string.IsNullOrWhiteSpace(lessonTitleLoc)) lessonTitle = lessonTitleLoc;
                if (!string.IsNullOrWhiteSpace(lessonSummaryLoc)) lessonSummary = lessonSummaryLoc;
            }

            demoLesson = new PublicDemoLessonDto(
                picked.Id,
                courseTitle,
                picked.LevelCode,
                lessonTitle,
                lessonSummary,
                picked.TheoryText,
                picked.ExamplesText,
                picked.ContentJson);
        }

        return new PublicLanguageDemoResponse(
            Code: language.Code.Value,
            Slug: SlugForCode(language.Code.Value),
            NativeName: language.NativeName,
            DefaultVariant: language.DefaultVariant,
            AccentColor: language.AccentColor,
            PublishedCoursesCount: langCourses.Count,
            PublishedLessonsCount: langCourses.Sum(c => c.PublishedLessonsCount),
            DemoLesson: demoLesson);
    }

    private static string NormalizeLanguageSlugOrCode(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "spanish" or "espanol" or "es" => "es",
        "german" or "deutsch" or "de" => "de",
        "french" or "francais" or "fr" => "fr",
        "english" or "en" => "en",
        var other => other
    };

    private static string SlugForCode(string code) => code.ToLowerInvariant() switch
    {
        "es" => "spanish",
        "de" => "german",
        "fr" => "french",
        "en" => "english",
        var other => other
    };
}
