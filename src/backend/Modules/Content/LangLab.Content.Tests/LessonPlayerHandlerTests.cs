using System.Reflection;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class LessonPlayerHandlerTests
{
    [Fact]
    public async Task GetPublishedLessonAsync_ComputesPrevNextSkippingDraftsAcrossModules()
    {
        var course = BuildCourseGraph(
            out var lesson1,
            out var draftLesson,
            out var lesson2InModule2);

        var handler = new GetPublishedLessonQueryHandler(new SingleCourseRepository(course));

        var firstOutcome = await handler.HandleAsync(lesson1.Id);
        var first = Assert.IsType<PublishedLessonDto>(firstOutcome.Value);
        Assert.Null(first.PreviousLessonId);
        Assert.Equal(lesson2InModule2.Id, first.NextLessonId);
        Assert.Equal(2, first.Syllabus.Count);

        var secondOutcome = await handler.HandleAsync(lesson2InModule2.Id);
        var second = Assert.IsType<PublishedLessonDto>(secondOutcome.Value);
        Assert.Equal(lesson1.Id, second.PreviousLessonId);
        Assert.Null(second.NextLessonId);

        var draftOutcome = await handler.HandleAsync(draftLesson.Id);
        var draftFailure = Assert.IsType<DomainFailure>(draftOutcome.Value);
        Assert.Equal(ContentErrorCodes.LessonNotFound, Assert.IsType<NotFoundFailure>(draftFailure.Value).Code);
    }

    [Fact]
    public async Task SaveProgressAndGetCourseProgress_PersistsCompletionAndPercentage()
    {
        var course = BuildCourseGraph(
            out var lesson1,
            out _,
            out _);

        var userId = Guid.CreateVersion7();
        var repository = new SingleCourseRepository(course);
        var saveProgressCommand = new SaveProgressCommandHandler(repository);
        var getPublishedLessonQuery = new GetPublishedLessonQueryHandler(repository);
        var getCourseProgressQuery = new GetCourseProgressQueryHandler(repository);

        var saveOutcome = await saveProgressCommand.HandleAsync(
            userId,
            lesson1.Id,
            new SaveLessonProgressRequest(100, true, """{"completedSections":["sec-1"]}""", "handbook-sec-1"));
        var saved = Assert.IsType<LessonProgressDto>(saveOutcome.Value);
        Assert.True(saved.IsCompleted);
        Assert.Equal(100, saved.ProgressPercent);
        Assert.Equal("handbook-sec-1", saved.LastSectionId);

        var loadedOutcome = await getPublishedLessonQuery.HandleAsync(lesson1.Id, userId);
        var loaded = Assert.IsType<PublishedLessonDto>(loadedOutcome.Value);
        Assert.NotNull(loaded.Progress);
        Assert.True(loaded.Progress!.IsCompleted);
        Assert.Equal("handbook-sec-1", loaded.Progress!.LastSectionId);
        Assert.Contains(lesson1.Id, loaded.CompletedLessonIds);

        var courseProgressOutcome = await getCourseProgressQuery.HandleAsync(userId, course.Slug);
        var courseProgress = Assert.IsType<CourseProgressSummaryDto>(courseProgressOutcome.Value);
        Assert.Equal(2, courseProgress.TotalLessons);
        Assert.Equal(1, courseProgress.CompletedLessons);
        Assert.Equal(50, courseProgress.ProgressPercent);

        var partial = new SaveLessonProgressRequest(67, false, """{"matchGameDone":false}""", "handbook-games");
        var lateSave = await saveProgressCommand.HandleAsync(userId, lesson1.Id, partial);
        Assert.True(Assert.IsType<LessonProgressDto>(lateSave.Value).IsCompleted);

        var reset = await saveProgressCommand.HandleAsync(userId, lesson1.Id, partial with { ResetTrainer = true });
        var reopened = Assert.IsType<LessonProgressDto>(reset.Value);
        Assert.False(reopened.IsCompleted);
        Assert.Null(reopened.CompletedAtUtc);
        Assert.Equal(67, reopened.ProgressPercent);
        Assert.Equal(partial.StateJson, reopened.StateJson);
        var updatedCourse = await getCourseProgressQuery.HandleAsync(userId, course.Slug);
        Assert.Equal(0, Assert.IsType<CourseProgressSummaryDto>(updatedCourse.Value).CompletedLessons);
    }

    [Fact]
    public async Task GetPublishedLessonAsync_AppliesLocalizedMetadataForRequestedLocale()
    {
        var course = BuildCourseGraph(out var lesson1, out _, out var lesson2);
        var module1 = course.Modules.First();
        var repo = new SingleCourseRepository(course, new Dictionary<(string, Guid, string), string>
        {
            [("Course", course.Id, "title")] = "Spanish A1",
            [("Module", module1.Id, "title")] = "Module 1",
            [("Lesson", lesson1.Id, "title")] = "Lesson 1",
            [("Lesson", lesson1.Id, "summary")] = "English summary"
        });
        var handler = new GetPublishedLessonQueryHandler(repo);

        var enOutcome = await handler.HandleAsync(lesson1.Id, userId: null, cancellationToken: default, locale: "en");
        var enDto = Assert.IsType<PublishedLessonDto>(enOutcome.Value);
        Assert.Equal("Spanish A1", enDto.CourseTitle);
        Assert.Equal("Module 1", enDto.ModuleTitle);
        Assert.Equal("Lesson 1", enDto.Title);
        Assert.Equal("English summary", enDto.Summary);
        Assert.Equal("Module 1", enDto.Syllabus[0].Title);
        Assert.Equal("Lesson 1", enDto.Syllabus[0].Lessons[0].Title);
        // Unlocalized lesson 2 falls back cleanly to base text
        Assert.Equal(lesson2.Title, enDto.Syllabus[1].Lessons[0].Title);

        // Ambient IUserSessionAccessor resolves locale automatically without passing locale parameter
        var ambientSession = new FixedSessionAccessor(UserSessionContext.AnonymousDefault with { UiLocale = "en" });
        var ambientHandler = new GetPublishedLessonQueryHandler(repo, ambientSession);
        var ambientOutcome = await ambientHandler.HandleAsync(lesson1.Id);
        var ambientDto = Assert.IsType<PublishedLessonDto>(ambientOutcome.Value);
        Assert.Equal("Spanish A1", ambientDto.CourseTitle);
        Assert.Equal("Lesson 1", ambientDto.Title);
    }

    private sealed class FixedSessionAccessor(UserSessionContext current) : IUserSessionAccessor
    {
        public UserSessionContext Current => current;
    }

    private static Course BuildCourseGraph(out Lesson lesson1, out Lesson draftLesson, out Lesson lesson2InModule2)
    {
        var course = (Course)Course.Create(
            (Slug)Slug.Create("spanish-a1").Value!,
            LanguageCode.FromTrusted(DefaultLocales.Spanish),
            DefaultLocales.Ukrainian,
            (Level)Level.Create(DefaultLocales.CefrScale, "A1").Value!,
            "Іспанська A1",
            "Базовий").Value!;

        var module1 = (CourseModule)CourseModule.Create(course.Id, "Модуль 1", "", 1).Value!;
        module1.Update("Модуль 1", "", PublicationStatus.Published, module1.Version);

        var module2 = (CourseModule)CourseModule.Create(course.Id, "Модуль 2", "", 2).Value!;
        module2.Update("Модуль 2", "", PublicationStatus.Published, module2.Version);

        lesson1 = (Lesson)Lesson.Create(module1.Id, (Slug)Slug.Create("l1").Value!, "Урок 1", "", "Теорія 1", "¡Hola!", 1).Value!;
        lesson1.Update("Урок 1", "", "Теорія 1", "¡Hola!", 1, PublicationStatus.Published, lesson1.Version);

        draftLesson = (Lesson)Lesson.Create(module1.Id, (Slug)Slug.Create("l-draft").Value!, "Чернетка", "", "T", "E", 2).Value!;

        lesson2InModule2 = (Lesson)Lesson.Create(module2.Id, (Slug)Slug.Create("l2").Value!, "Урок 2", "", "Теорія 2", "¿Cómo estás?", 1).Value!;
        lesson2InModule2.Update("Урок 2", "", "Теорія 2", "¿Cómo estás?", 1, PublicationStatus.Published, lesson2InModule2.Version);

        var lessonsField = typeof(CourseModule).GetField("_lessons", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<Lesson>)lessonsField.GetValue(module1)!).AddRange([lesson1, draftLesson]);
        ((List<Lesson>)lessonsField.GetValue(module2)!).Add(lesson2InModule2);

        var modulesField = typeof(Course).GetField("_modules", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((List<CourseModule>)modulesField.GetValue(course)!).AddRange([module1, module2]);

        course.Publish(true, course.Version);
        return course;
    }

    private sealed class SingleCourseRepository(
        Course course,
        IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string>? localizedTexts = null) : ILessonPlayerRepository
    {
        private readonly Dictionary<(Guid UserId, Guid LessonId), LessonProgress> _progress = new();

        public Task<IReadOnlyDictionary<(string EntityType, Guid EntityId, string Field), string>> FindLocalizedTextsAsync(
            IReadOnlyCollection<Guid> entityIds,
            string locale,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(localizedTexts ?? new Dictionary<(string EntityType, Guid EntityId, string Field), string>());

        public Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Course?>(course);

        public Task<Course?> FindPublishedCourseBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult<Course?>(string.Equals(course.Slug, slug, StringComparison.OrdinalIgnoreCase) ? course : null);

        public Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_progress.GetValueOrDefault((userId, lessonId)));

        public Task<IReadOnlyList<Guid>> FindCompletedLessonIdsForCourseAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                _progress.Values.Where(p => p.UserId == userId && p.IsCompleted).Select(p => p.LessonId).ToArray());

        public Task<LessonProgress> UpsertLessonProgressAsync(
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
            if (_progress.TryGetValue((userId, lessonId), out var existing))
            {
                existing.Update(progressPercent, isCompleted, stateJson, nowUtc, lastSectionId, resetTrainer: resetTrainer);
                return Task.FromResult(existing);
            }

            var created = LessonProgress.Create(userId, lessonId, progressPercent, isCompleted, stateJson, nowUtc, lastSectionId);
            _progress[(userId, lessonId)] = created;
            return Task.FromResult(created);
        }
    }
}
