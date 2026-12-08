using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Vocabulary.LearningPaths;

public sealed class LearningPathHandler(
    ILearningPathRepository repository,
    TimeProvider? timeProvider = null)
{
    private static readonly string[] CefrLevelsOrder = ["A1", "A2", "B1", "B2", "C1", "C2"];
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<CourseEnrollmentDto>> EnrollAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseByIdWithGraphAsync(courseId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var existing = await repository.FindEnrollmentAsync(userId, course.Id, cancellationToken);
        if (existing is not null)
        {
            return new CourseEnrollmentDto(
                existing.Id,
                course.Id,
                course.Slug,
                course.Title,
                course.TargetLanguage.Value,
                course.LevelCode,
                existing.StartedAtUtc,
                NewlyEnrolled: false);
        }

        var enrollment = CourseEnrollment.Create(userId, course.Id, _timeProvider.GetUtcNow());
        await repository.AddEnrollmentAsync(enrollment, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new CourseEnrollmentDto(
            enrollment.Id,
            course.Id,
            course.Slug,
            course.Title,
            course.TargetLanguage.Value,
            course.LevelCode,
            enrollment.StartedAtUtc,
            NewlyEnrolled: true);
    }

    public async Task<LearningPathDto> GetLearningPathAsync(
        Guid userId,
        string targetLanguageCode,
        string? courseSlug = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var courses = await repository.GetPublishedCoursesWithGraphByLanguageAsync(lang, cancellationToken);
        var enrollments = await repository.GetUserEnrollmentsAsync(userId, cancellationToken);
        var enrolledCourseIds = enrollments.Select(e => e.CourseId).ToHashSet();

        var allLessonIds = courses
            .SelectMany(c => c.Modules.Where(m => m.Status == PublicationStatus.Published))
            .SelectMany(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .Select(l => l.Id)
            .Distinct()
            .ToArray();

        var progresses = allLessonIds.Length == 0
            ? []
            : await repository.GetUserLessonProgressesAsync(userId, allLessonIds, cancellationToken);
        var progressByLesson = progresses.ToDictionary(p => p.LessonId);

        var lexemeCounts = allLessonIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await repository.GetLexemeCountsByLessonIdsAsync(allLessonIds, cancellationToken);

        Course? activeCourse = null;
        if (!string.IsNullOrWhiteSpace(courseSlug))
        {
            activeCourse = courses.FirstOrDefault(c =>
                string.Equals(c.Slug, courseSlug.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        activeCourse ??= courses.FirstOrDefault(c => enrolledCourseIds.Contains(c.Id))
            ?? courses.FirstOrDefault();

        return BuildLearningPathDto(
            lang.Value,
            courses,
            activeCourse,
            enrolledCourseIds,
            progressByLesson,
            lexemeCounts);
    }

    public async Task<Outcome<LearningPathDto>> GetCoursePathAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseByIdWithGraphAsync(courseId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return await GetLearningPathAsync(userId, course.TargetLanguage.Value, course.Slug, cancellationToken);
    }

    public async Task<Outcome<IReadOnlyList<LessonLexemeItemDto>>> GetLessonVocabularyAsync(
        Guid lessonId,
        Guid? userId,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.IsPublishedLessonAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var links = await repository.GetLessonLexemesAsync(lessonId, cancellationToken);
        if (links.Count == 0)
        {
            return Array.Empty<LessonLexemeItemDto>();
        }

        var savedByLexeme = new Dictionary<Guid, Guid>();
        if (userId is { } uid)
        {
            var lang = links[0].Lexeme.TargetLanguage;
            var userWords = await repository.GetUserWordsAsync(uid, lang, cancellationToken);
            foreach (var uw in userWords)
            {
                if (uw.LexemeId is { } lid)
                {
                    savedByLexeme[lid] = uw.Id;
                }
            }
        }

        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var items = links
            .OrderBy(x => x.Link.Position)
            .Select(x =>
            {
                var tr = x.Lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                    ?? x.Lexeme.Translations.FirstOrDefault();
                savedByLexeme.TryGetValue(x.Lexeme.Id, out var savedId);

                return new LessonLexemeItemDto(
                    x.Lexeme.Id,
                    x.Lexeme.Lemma,
                    x.Lexeme.PartOfSpeech,
                    x.Lexeme.LevelCode,
                    x.Lexeme.PronunciationIpa,
                    x.Lexeme.GrammarAttributesJson,
                    tr?.Translation ?? string.Empty,
                    tr?.Notes,
                    x.Link.ContextExample,
                    x.Link.Position,
                    savedId == Guid.Empty ? null : savedId);
            })
            .ToArray();

        return items;
    }

    private static LearningPathDto BuildLearningPathDto(
        string targetLanguage,
        IReadOnlyList<Course> courses,
        Course? activeCourse,
        HashSet<Guid> enrolledCourseIds,
        IReadOnlyDictionary<Guid, LessonProgress> progressByLesson,
        IReadOnlyDictionary<Guid, int> lexemeCounts)
    {
        var levelNodes = new List<CefrLevelNodeDto>(CefrLevelsOrder.Length);
        foreach (var lvl in CefrLevelsOrder)
        {
            var matched = courses.FirstOrDefault(c => string.Equals(c.LevelCode, lvl, StringComparison.OrdinalIgnoreCase));
            if (matched is null)
            {
                levelNodes.Add(new CefrLevelNodeDto(lvl, null, null, null, "Upcoming", 0));
                continue;
            }

            var visLessons = matched.Modules
                .Where(m => m.Status == PublicationStatus.Published)
                .SelectMany(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
                .ToArray();
            var completed = visLessons.Count(l => progressByLesson.TryGetValue(l.Id, out var p) && p.IsCompleted);
            var pct = visLessons.Length == 0 ? 0 : (int)Math.Round((completed * 100.0) / visLessons.Length, MidpointRounding.AwayFromZero);

            var status = activeCourse?.Id == matched.Id
                ? "Active"
                : pct >= 100
                    ? "Completed"
                    : "Available";

            levelNodes.Add(new CefrLevelNodeDto(lvl, matched.Slug, matched.Id, matched.Title, status, pct));
        }

        if (activeCourse is null)
        {
            return new LearningPathDto(
                targetLanguage,
                null,
                null,
                null,
                null,
                null,
                IsEnrolled: false,
                0,
                0,
                0,
                0,
                null,
                null,
                null,
                levelNodes,
                []);
        }

        var publishedModules = activeCourse.Modules
            .Where(m => m.Status == PublicationStatus.Published)
            .OrderBy(m => m.Position)
            .ToArray();

        var moduleDtos = new List<LearningPathModuleDto>(publishedModules.Length);
        var foundActiveModule = false;
        Guid? nextLessonId = null;
        string? nextLessonTitle = null;
        string? nextModuleTitle = null;
        var totalLessonsInCourse = 0;
        var completedLessonsInCourse = 0;

        foreach (var module in publishedModules)
        {
            var visibleLessons = module.Lessons
                .Where(l => l.Status == PublicationStatus.Published)
                .OrderBy(l => l.Position)
                .ToArray();

            if (visibleLessons.Length == 0)
            {
                continue;
            }

            var lessonItems = visibleLessons.Select(l =>
            {
                progressByLesson.TryGetValue(l.Id, out var prog);
                lexemeCounts.TryGetValue(l.Id, out var lexCount);
                return new LearningPathLessonItemDto(
                    l.Id,
                    l.Slug,
                    l.Title,
                    l.Summary,
                    l.Position,
                    prog?.IsCompleted ?? false,
                    prog?.ProgressPercent ?? 0,
                    lexCount);
            }).ToArray();

            var modTotal = lessonItems.Length;
            var modCompleted = lessonItems.Count(l => l.IsCompleted);
            var modPercent = (int)Math.Round((modCompleted * 100.0) / modTotal, MidpointRounding.AwayFromZero);
            totalLessonsInCourse += modTotal;
            completedLessonsInCourse += modCompleted;

            string modStatus;
            if (modCompleted >= modTotal)
            {
                modStatus = "Completed";
            }
            else if (!foundActiveModule)
            {
                modStatus = "Active";
                foundActiveModule = true;
            }
            else
            {
                modStatus = "Locked";
            }

            var modNextLesson = lessonItems.FirstOrDefault(l => !l.IsCompleted) ?? lessonItems[0];
            if (nextLessonId is null && modCompleted < modTotal)
            {
                nextLessonId = modNextLesson.LessonId;
                nextLessonTitle = modNextLesson.Title;
                nextModuleTitle = module.Title;
            }

            moduleDtos.Add(new LearningPathModuleDto(
                module.Id,
                module.Title,
                module.Summary,
                module.Position,
                modStatus,
                modTotal,
                modCompleted,
                modPercent,
                modNextLesson.LessonId,
                lessonItems));
        }

        // If every lesson is completed, point NextLesson to the last lesson for review
        if (nextLessonId is null && moduleDtos.Count > 0)
        {
            var lastMod = moduleDtos[^1];
            nextLessonId = lastMod.Lessons[^1].LessonId;
            nextLessonTitle = lastMod.Lessons[^1].Title;
            nextModuleTitle = lastMod.Title;
        }

        var overallPercent = totalLessonsInCourse == 0
            ? 0
            : (int)Math.Round((completedLessonsInCourse * 100.0) / totalLessonsInCourse, MidpointRounding.AwayFromZero);

        var completedMods = moduleDtos.Count(m => m.Status == "Completed");
        var inProgressMods = moduleDtos.Count(m => m.Status == "Active");
        var remainingMods = moduleDtos.Count(m => m.Status == "Locked");

        return new LearningPathDto(
            targetLanguage,
            activeCourse.Id,
            activeCourse.Slug,
            activeCourse.Title,
            activeCourse.Summary,
            activeCourse.LevelCode,
            enrolledCourseIds.Contains(activeCourse.Id),
            overallPercent,
            completedMods,
            inProgressMods,
            remainingMods,
            nextLessonId,
            nextLessonTitle,
            nextModuleTitle,
            levelNodes,
            moduleDtos);
    }

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
