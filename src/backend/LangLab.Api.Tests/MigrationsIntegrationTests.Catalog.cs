using DotNet.Testcontainers.Builders;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Application.Taxonomy;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Content.Infrastructure.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    [Fact]
    public async Task Catalog_localizes_beyond_editor_preview_and_rotates_both_replicas_after_commit()
    {
        await using var redis = new ContainerBuilder("redis:7-alpine").WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379)).Build();
        await redis.StartAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = $"{redis.Hostname}:{redis.GetMappedPublicPort(6379)}"
        }).Build();

        static ServiceProvider Host()
        {
            var services = new ServiceCollection().AddLogging();
            services.AddHybridCache();
            return services.BuildServiceProvider();
        }
        await using var first = Host();
        await using var second = Host();
        await using var writes = new CatalogCache(config, first.GetRequiredService<HybridCache>(), NullLogger<CatalogCache>.Instance);
        await using var reads = new CatalogCache(config, second.GetRequiredService<HybridCache>(), NullLogger<CatalogCache>.Instance);
        Assert.True(await reads.PingAsync(default));
        var options = new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(_sqlContainer.GetConnectionString(),
            sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        await using var source = new ContentDbContext(options);
        await using var replica = new ContentDbContext(options);
        await source.Database.MigrateAsync();
        var courses = Enumerable.Range(1, 21).Select(index =>
        {
            var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted($"catalog-{index}"),
                LanguageCode.FromTrusted("es"), "en", Level.FromTrusted("CEFR", "A1"),
                index == 21 ? "Travel" : "Course", "Intro").Value);
            course.Publish(true, course.Version);
            return course;
        }).ToArray();
        source.Courses.AddRange(courses);
        var target = courses.Last();
        var module = Assert.IsType<CourseModule>(CourseModule.Create(target.Id, "Lessons", "Start", 1).Value);
        module.Update("Lessons", "Start", PublicationStatus.Published, module.Version);
        source.Modules.Add(module);
        var lessons = Enumerable.Range(1, 13).Select(i =>
        {
            var title = $"Lesson {i}";
            var lesson = Assert.IsType<Lesson>(Lesson.Create(module.Id, Slug.FromTrusted($"catalog-lesson-{i}"),
                title, "Intro", "Theory", "Example", i).Value);
            lesson.Update(title, "Intro", "Theory", "Example", i, PublicationStatus.Published, lesson.Version);
            return lesson;
        }).ToArray();
        source.Lessons.AddRange(lessons);
        await source.SaveChangesAsync();

        var catalog = new PublicCatalogRepository(replica, reads);
        var editor = new EfTaxonomyRepository(source, writes);
        var handler = new UpsertTranslationCommandHandler(editor, new TestClock());
        var query = new CatalogCoursesQuery(PageSize: 10, Locale: "uk");
        var firstPage = await catalog.SearchPublishedAsync(query);
        var secondPage = await catalog.SearchPublishedAsync(query with { Page = 2 });
        Assert.Equal(20, firstPage.Items.Concat(secondPage.Items).Select(x => x.Id).Distinct().Count());
        async Task<string> LastTitle() => Assert.Single((await catalog.SearchPublishedAsync(query with { Page = 3 })).Items).Title;
        Assert.Equal("Travel", await LastTitle());
        Assert.Equal("Travel", (await catalog.FindPublishedBySlugAsync("catalog-21", "uk"))!.Title);
        Assert.DoesNotContain(await editor.GetCourseTranslationsAsync(null, "uk"), x => x.EntityId == target.Id);
        async Task<TranslationFieldPairDto> Translate(string kind, Guid id, string field, string value) =>
            Assert.IsType<TranslationFieldPairDto>((await handler.HandleAsync(new UpsertTranslationRequest(kind, id, field, "uk", value))).Value);
        Assert.Equal("en", (await Translate("Course", target.Id, "title", "Подорож")).BaseLocale);
        Assert.Equal("Start", (await Translate("Module", module.Id, "summary", "Початок")).BaseValue);
        Assert.Equal("Lesson 13", (await Translate("Lesson", lessons.Last().Id, "title", "Урок")).BaseValue);
        Assert.Equal("Подорож", await LastTitle());
        var detail = await catalog.FindPublishedBySlugAsync("catalog-21", "uk");
        Assert.Equal("Подорож", detail!.Title);
        Assert.Equal("Початок", Assert.Single(detail.Modules).Summary);
        Assert.Equal("Урок", detail.Modules.Single().Lessons.Last().Title);
        Assert.Contains(await editor.GetCourseTranslationsAsync(target.Id, "uk"),
            x => x.EntityId == lessons.Last().Id && x.EffectiveValue == "Урок");
        var cleared = await Translate("Course", target.Id, "title", "  ");
        Assert.True(cleared.UsingFallback);
        Assert.Equal("Travel", cleared.EffectiveValue);
        Assert.Equal("Travel", await LastTitle());
        Assert.Equal("Travel", (await catalog.FindPublishedBySlugAsync("catalog-21", "uk"))!.Title);
    }
}
