using DotNet.Testcontainers.Builders;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Infrastructure.Catalog;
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
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    [Fact]
    public async Task Catalog_search_keeps_accented_substrings_counts_and_all_planner_candidates()
    {
        var options = new DbContextOptionsBuilder<ContentDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(),
                sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var dependencies = new ServiceCollection().AddLogging();
        dependencies.AddHybridCache();
        await using var services = dependencies.BuildServiceProvider();
        await using var cache = new CatalogCache(Options.Create(new CatalogCacheOptions()), services.GetRequiredService<HybridCache>(),
            NullLogger<CatalogCache>.Instance);

        var course = Assert.IsType<Course>(Course.Create(Slug.FromTrusted("coffee"), LanguageCode.FromTrusted("es"),
            "uk", Level.FromTrusted("CEFR", "A1"), "Un café", "Intro").Value);
        course.Publish(true, course.Version);
        var module = Assert.IsType<CourseModule>(CourseModule.Create(course.Id, "Lessons", "", 1).Value);
        module.Update(module.Title, module.Summary, PublicationStatus.Published, module.Version);
        db.AddRange(course, module);
        const int published = 101;
        var lessons = Enumerable.Range(1, published + 1).Select(i =>
        {
            var lesson = Assert.IsType<Lesson>(Lesson.Create(module.Id, Slug.FromTrusted($"lesson-{i}"),
                $"Lesson {i}", "", "Theory", "", i).Value);
            if (i <= published)
                lesson.Update(lesson.Title, "", "Theory", "", i, PublicationStatus.Published, lesson.Version);
            return lesson;
        }).ToArray();
        db.AddRange(lessons);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var admin = new AdminContentRepository(db, cache);
        var catalog = new PublicCatalogRepository(db, cache);
        foreach (var term in new[] { "AFÉ", "afé" })
        {
            var row = Assert.Single((await admin.SearchCoursesAsync(new AdminCoursesQuery(term, "es"))).Items);
            Assert.Equal(1, row.ModuleCount);
            Assert.Equal(lessons.Length, row.LessonCount);
            Assert.Equal(course.Id, Assert.Single((await catalog.SearchPublishedAsync(new CatalogCoursesQuery(term, "es"))).Items).Id);
        }

        Assert.Empty((await admin.SearchCoursesAsync(new AdminCoursesQuery("%", "es"))).Items);
        var candidates = await new PublishedLessonCatalogReader(db).GetPublishedLessonsAsync("es");
        Assert.Equal(lessons.Take(published).Select(l => l.Id), candidates.Select(c => c.LessonId));
        Assert.Empty(db.ChangeTracker.Entries());

        var draft = await db.Lessons.SingleAsync(l => l.Id == lessons[published].Id);
        db.LessonRevisions.Add(LessonRevision.Create(draft.Id, "es", 1, draft.Title, "", "Theory", "",
            null, null, false, null, DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
        await admin.RemoveLessonAsync(draft);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(PublicationStatus.Archived, (await db.Lessons.SingleAsync(l => l.Id == draft.Id)).Status);
        Assert.True(await db.LessonRevisions.AnyAsync(r => r.LessonId == draft.Id));
    }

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
        await using var writes = new CatalogCache(
            Options.Create(new CatalogCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            first.GetRequiredService<HybridCache>(), NullLogger<CatalogCache>.Instance);
        await using var reads = new CatalogCache(
            Options.Create(new CatalogCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            second.GetRequiredService<HybridCache>(), NullLogger<CatalogCache>.Instance);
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
