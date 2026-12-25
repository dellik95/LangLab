using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Curriculum.Catalog;
using LangLab.Content.Domain.Constants;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class PublicCatalogHandlerTests
{
    [Fact]
    public async Task SearchAsync_NormalizesFiltersAndClampsPagination()
    {
        var repo = new RecordingPublicCatalogRepository();
        var handler = new SearchCatalogCoursesQueryHandler(repo);

        var result = await handler.HandleAsync(new CatalogCoursesQuery(
            Search: "  español  ",
            TargetLanguage: " ES ",
            InstructionLocale: " UK ",
            LevelCode: " a1 ",
            Page: -3,
            PageSize: 999));

        Assert.NotNull(repo.LastQuery);
        Assert.Equal("español", repo.LastQuery.Search);
        Assert.Equal("es", repo.LastQuery.TargetLanguage);
        Assert.Equal("uk", repo.LastQuery.InstructionLocale);
        Assert.Equal("A1", repo.LastQuery.LevelCode);
        Assert.Equal(1, repo.LastQuery.Page);
        Assert.Equal(100, repo.LastQuery.PageSize);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task GetBySlugAsync_MissingOrUnpublishedCourse_ReturnsNotFound()
    {
        var repo = new RecordingPublicCatalogRepository();
        var handler = new GetCatalogCourseBySlugQueryHandler(repo);

        var outcome = await handler.HandleAsync("draft-course");

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var notFound = Assert.IsType<NotFoundFailure>(failure.Value);
        Assert.Equal(ContentErrorCodes.CourseNotFound, notFound.Code);
    }

    [Fact]
    public async Task GetBySlugAsync_PublishedCourse_ReturnsOrderedSyllabus()
    {
        var repo = new RecordingPublicCatalogRepository();
        var handler = new GetCatalogCourseBySlugQueryHandler(repo);

        var outcome = await handler.HandleAsync("  SPANISH-A1  ");

        var detail = Assert.IsType<PublicCourseDetailDto>(outcome.Value);
        Assert.Equal("spanish-a1", detail.Slug);
        Assert.Single(detail.Modules);
        Assert.Equal(["l-1", "l-2"], detail.Modules[0].Lessons.Select(l => l.Slug).ToArray());
    }

    private sealed class RecordingPublicCatalogRepository : IPublicCatalogRepository
    {
        public CatalogCoursesQuery? LastQuery { get; private set; }

        public Task<PagedPublicCatalogResponse> SearchPublishedAsync(
            CatalogCoursesQuery query,
            CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            var card = new PublicCourseCardDto(
                Guid.NewGuid(),
                "spanish-a1",
                "es",
                "uk",
                "CEFR",
                "A1",
                "Іспанська A1",
                "Опис",
                null,
                1,
                2);
            return Task.FromResult(new PagedPublicCatalogResponse([card], query.Page, query.PageSize, 1, 1));
        }

        public Task<PublicCourseDetailDto?> FindPublishedBySlugAsync(
            string slug,
            string? locale = null,
            CancellationToken cancellationToken = default)
        {
            if (slug != "spanish-a1")
            {
                return Task.FromResult<PublicCourseDetailDto?>(null);
            }

            var detail = new PublicCourseDetailDto(
                Guid.NewGuid(),
                "spanish-a1",
                "es",
                "uk",
                "CEFR",
                "A1",
                "Іспанська A1",
                "Опис",
                null,
                [
                    new PublicSyllabusModuleDto(
                        Guid.NewGuid(),
                        "Модуль 1",
                        "Вступ",
                        1,
                        [
                            new PublicSyllabusLessonDto(Guid.NewGuid(), "l-1", "Урок 1", "", 1),
                            new PublicSyllabusLessonDto(Guid.NewGuid(), "l-2", "Урок 2", "", 2)
                        ])
                ]);
            return Task.FromResult<PublicCourseDetailDto?>(detail);
        }
    }
}
