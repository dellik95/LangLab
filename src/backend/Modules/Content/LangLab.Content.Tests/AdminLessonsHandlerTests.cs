using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class AdminLessonsHandlerTests
{
    private static (Course Course, CourseModule Module) CreateCourseAndModule()
    {
        var slug = (Slug)Slug.Create("spanish-a1").Value!;
        var level = (Level)Level.Create(DefaultLocales.CefrScale, "A1").Value!;
        var course = (Course)Course.Create(
            slug,
            LanguageCode.FromTrusted(DefaultLocales.Spanish),
            DefaultLocales.Ukrainian,
            level,
            "Іспанська A1",
            "Базовий курс").Value!;
        var module = (CourseModule)CourseModule.Create(course.Id, "Модуль 1", "Вступ", 1).Value!;
        return (course, module);
    }

    [Fact]
    public async Task CreateAsync_DuplicateSlugInSameModule_ReturnsConflict()
    {
        var repo = new AdminCoursesHandlerTests.InMemoryAdminContentRepository();
        var (course, module) = CreateCourseAndModule();
        repo.Courses.Add(course);
        repo.Modules.Add(module);
        var handler = new CreateAdminLessonCommandHandler(repo, new ContentPublishingAndMediaTests.FakeCmsRepository());

        var first = await handler.HandleAsync(module.Id, new CreateLessonRequest(
            "greetings",
            "Привітання",
            "Як вітатися іспанською",
            "Використовуйте ¡Hola! та ¡Buenos días!",
            "¡Hola! ¿Cómo estás?"));
        var created = Assert.IsType<AdminLessonDetailDto>(first.Value);
        Assert.Equal(1, created.Position);
        Assert.Equal(PublicationStatus.Draft, created.Status);

        var duplicate = await handler.HandleAsync(module.Id, new CreateLessonRequest(
            "greetings",
            "Дублікат",
            "Опис",
            "Теорія",
            "Приклади"));
        var failure = Assert.IsType<DomainFailure>(duplicate.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.LessonDuplicateSlug, conflict.Code);
    }

    [Fact]
    public async Task UpdateAndPreviewAsync_DraftLessonPreviewWorksAndStaleVersionReturnsConflict()
    {
        var repo = new AdminCoursesHandlerTests.InMemoryAdminContentRepository();
        var (course, module) = CreateCourseAndModule();
        repo.Courses.Add(course);
        repo.Modules.Add(module);
        var createAdminLessonCommand = new CreateAdminLessonCommandHandler(repo, new ContentPublishingAndMediaTests.FakeCmsRepository());
        var getAdminLessonPreviewQuery = new GetAdminLessonPreviewQueryHandler(repo);
        var updateAdminLessonCommand = new UpdateAdminLessonCommandHandler(repo);

        var created = Assert.IsType<AdminLessonDetailDto>((await createAdminLessonCommand.HandleAsync(
            module.Id,
            new CreateLessonRequest("ser-estar", "Ser vs Estar", "Різниця", "Теорія", "Yo soy estudiante."))).Value);

        var previewOutcome = await getAdminLessonPreviewQuery.HandleAsync(created.Id);
        var preview = Assert.IsType<AdminLessonPreviewDto>(previewOutcome.Value);
        Assert.Equal(PublicationStatus.Draft, preview.Status);
        Assert.Equal(DefaultLocales.Spanish, preview.TargetLanguage);
        Assert.Equal("spanish-a1", preview.CourseSlug);

        var updated = Assert.IsType<AdminLessonDetailDto>((await updateAdminLessonCommand.HandleAsync(
            created.Id,
            new UpdateLessonRequest("Ser vs Estar v2", "Різниця", "Оновлена теорія", "Yo estoy en casa.", 1, PublicationStatus.Published, created.Version))).Value);
        Assert.Equal(2, updated.Version);
        Assert.Equal(PublicationStatus.Published, updated.Status);

        var stale = await updateAdminLessonCommand.HandleAsync(
            created.Id,
            new UpdateLessonRequest("Stale", "S", "T", "E", 1, PublicationStatus.Draft, created.Version));
        var failure = Assert.IsType<DomainFailure>(stale.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.LessonVersionConflict, conflict.Code);
    }
}
