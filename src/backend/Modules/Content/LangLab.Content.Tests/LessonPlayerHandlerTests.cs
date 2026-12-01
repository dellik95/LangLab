using System.Reflection;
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

        var handler = new LessonPlayerHandler(new SingleCourseRepository(course));

        var firstOutcome = await handler.GetPublishedLessonAsync(lesson1.Id);
        var first = Assert.IsType<PublishedLessonDto>(firstOutcome.Value);
        Assert.Null(first.PreviousLessonId);
        Assert.Equal(lesson2InModule2.Id, first.NextLessonId);
        Assert.Equal(2, first.Syllabus.Count);

        var secondOutcome = await handler.GetPublishedLessonAsync(lesson2InModule2.Id);
        var second = Assert.IsType<PublishedLessonDto>(secondOutcome.Value);
        Assert.Equal(lesson1.Id, second.PreviousLessonId);
        Assert.Null(second.NextLessonId);

        var draftOutcome = await handler.GetPublishedLessonAsync(draftLesson.Id);
        var draftFailure = Assert.IsType<DomainFailure>(draftOutcome.Value);
        Assert.Equal(ContentErrorCodes.LessonNotFound, Assert.IsType<NotFoundFailure>(draftFailure.Value).Code);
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

    private sealed class SingleCourseRepository(Course course) : ILessonPlayerRepository
    {
        public Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Course?>(course);
    }
}
