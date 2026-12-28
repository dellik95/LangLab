using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class AdminModulesHandlerTests
{
    private static Course CreateCourse()
    {
        var slug = (Slug)Slug.Create("spanish-a1").Value!;
        var level = (Level)Level.Create(DefaultLocales.CefrScale, "A1").Value!;
        return (Course)Course.Create(
            slug,
            LanguageCode.FromTrusted(DefaultLocales.Spanish),
            DefaultLocales.Ukrainian,
            level,
            "Іспанська A1",
            "Базовий курс").Value!;
    }

    [Fact]
    public async Task CreateAndReorderAsync_AssignsSequentialPositionsWithoutCollisions()
    {
        var repo = new AdminCoursesHandlerTests.InMemoryAdminContentRepository();
        var course = CreateCourse();
        repo.Courses.Add(course);
        var createAdminModuleCommand = new CreateAdminModuleCommandHandler(repo);
        var reorderAdminModuleCommand = new ReorderAdminModuleCommandHandler(repo);

        var m1 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("Модуль 1", "Опис 1"))).Value);
        var m2 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("Модуль 2", "Опис 2"))).Value);
        var m3 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("Модуль 3", "Опис 3"))).Value);

        Assert.Equal(1, m1.Position);
        Assert.Equal(2, m2.Position);
        Assert.Equal(3, m3.Position);

        var reorderedOutcome = await reorderAdminModuleCommand.HandleAsync(course.Id, new ReorderModulesRequest([m3.Id, m1.Id, m2.Id]));
        var reordered = Assert.IsAssignableFrom<IReadOnlyList<AdminModuleDetailDto>>(reorderedOutcome.Value);

        Assert.Equal([m3.Id, m1.Id, m2.Id], reordered.Select(m => m.Id).ToArray());
        Assert.Equal([1, 2, 3], reordered.Select(m => m.Position).ToArray());
    }

    [Fact]
    public async Task UpdateAsync_StaleExpectedVersion_ReturnsConflict()
    {
        var repo = new AdminCoursesHandlerTests.InMemoryAdminContentRepository();
        var course = CreateCourse();
        repo.Courses.Add(course);
        var createAdminModuleCommand = new CreateAdminModuleCommandHandler(repo);
        var updateAdminModuleCommand = new UpdateAdminModuleCommandHandler(repo);

        var created = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("M1", "S1"))).Value);
        var updated = Assert.IsType<AdminModuleDetailDto>((await updateAdminModuleCommand.HandleAsync(
            created.Id,
            new UpdateModuleRequest("M1 v2", "S1", PublicationStatus.Published, created.Version))).Value);
        Assert.Equal(2, updated.Version);

        var stale = await updateAdminModuleCommand.HandleAsync(
            created.Id,
            new UpdateModuleRequest("M1 stale", "S1", PublicationStatus.Draft, created.Version));

        var failure = Assert.IsType<DomainFailure>(stale.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.ModuleVersionConflict, conflict.Code);
    }

    [Fact]
    public async Task DeleteAsync_CompactsRemainingModulePositions()
    {
        var repo = new AdminCoursesHandlerTests.InMemoryAdminContentRepository();
        var course = CreateCourse();
        repo.Courses.Add(course);
        var createAdminModuleCommand = new CreateAdminModuleCommandHandler(repo);
        var deleteAdminModuleCommand = new DeleteAdminModuleCommandHandler(repo);

        var m1 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("M1", ""))).Value);
        var m2 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("M2", ""))).Value);
        var m3 = Assert.IsType<AdminModuleDetailDto>((await createAdminModuleCommand.HandleAsync(course.Id, new CreateModuleRequest("M3", ""))).Value);

        var deleteOutcome = await deleteAdminModuleCommand.HandleAsync(m2.Id);
        Assert.IsType<Success>(deleteOutcome.Value);

        var remaining = await repo.GetCourseModulesOrderedAsync(course.Id);
        Assert.Equal([m1.Id, m3.Id], remaining.Select(m => m.Id).ToArray());
        Assert.Equal([1, 2], remaining.Select(m => m.Position).ToArray());
    }
}
