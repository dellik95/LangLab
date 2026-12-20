extern alias Importer;

using LangLab.Content.Application.Import;
using LangLab.Content.Infrastructure.Import;
using DotNet.Testcontainers.Builders;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Catalog;
using Importer::LangLab.ContentImporter;
using LangLab.Content.Application.Languages;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Languages;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class ContentImportTransactionTests
{
    [Fact]
    public async Task Package_images_are_scoped_to_references_and_commit_with_the_course()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var options = new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(sql.GetConnectionString(),
            builder => builder.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        await using var db = new ContentDbContext(options);
        await db.Database.MigrateAsync();
        var services = new ServiceCollection().AddLogging();
        services.AddHybridCache();
        await using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<HybridCache>();
        await using var catalog = new CatalogCache(Options.Create(new CatalogCacheOptions()),
            cache, NullLogger<CatalogCache>.Instance);
        var directory = Directory.CreateTempSubdirectory("langlab-package-");
        try
        {
            var images = directory.CreateSubdirectory(Path.Combine("public", "images"));
            var path = Path.Combine(images.FullName, "cover.png");
            var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAFgQIAK+LOmwAAAABJRU5ErkJggg==");
            await File.WriteAllBytesAsync(path, bytes);
            await File.WriteAllTextAsync(Path.Combine(images.FullName, "unrelated.png"), "unrelated");

            Task<ImportSummaryReport> Import(ContentDbContext context, bool preview = false) =>
                new ContentImportEngine(new EfContentImportRepository(context, catalog),
                    new TargetLanguageValidator(new LanguageRegistryReader(context, cache)), TimeProvider.System)
                    .RunAsync(new Package(false, "/images/cover.png"), directory.FullName, SpanishLanguageSeed.Code, preview);

            var preview = await Import(db, true);
            Assert.Empty(preview.Errors);
            Assert.Equal(1, preview.CreatedImages);
            Assert.Empty(await db.MediaAssets.ToListAsync());
            await using var failed = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>(options)
                .AddInterceptors(new FailAfterSave()).Options);
            await Assert.ThrowsAsync<IOException>(() => Import(failed));
            Assert.Empty(await db.Courses.ToListAsync());
            Assert.Empty(await db.MediaAssets.ToListAsync());

            var applied = await Import(db);
            Assert.Empty(applied.Errors);
            Assert.Equal(preview.Decisions, applied.Decisions);
            Assert.Equal(preview.CreatedImages, applied.CreatedImages);
            var original = await db.MediaAssets.AsNoTracking().SingleAsync();
            Assert.Equal(original.Id, (await db.Courses.AsNoTracking().SingleAsync()).CoverAssetId);
            Assert.Equal(0, (await Import(db)).CreatedImages);

            await File.WriteAllBytesAsync(path, [.. bytes, 1]);
            Assert.Equal(1, (await Import(db)).CreatedImages);
            Assert.NotEqual(original.Id, (await db.Courses.AsNoTracking().SingleAsync()).CoverAssetId);
            Assert.Equal(2, await db.MediaAssets.CountAsync());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Reorder_rolls_back_after_first_save_and_rejects_a_stale_plan()
    {
        await using var container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await container.StartAsync();
        var connection = container.GetConnectionString();
        ContentDbContext Open(params IInterceptor[] interceptors) => new(
            new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(connection,
                s => s.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
                .AddInterceptors(interceptors).Options);

        var services = new ServiceCollection();
        services.AddLogging().AddHybridCache();
        await using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<HybridCache>();
        var catalog = new CatalogCache(Options.Create(new CatalogCacheOptions()), cache, NullLogger<CatalogCache>.Instance);
        Task<ImportSummaryReport> Import(ContentDbContext db, bool swap = true) =>
            new ContentImportEngine(new EfContentImportRepository(db, catalog),
                new TargetLanguageValidator(new LanguageRegistryReader(db, cache)), TimeProvider.System)
                .RunAsync(new Package(swap), "", SpanishLanguageSeed.Code, dryRun: false);

        await using var setup = Open();
        await setup.Database.MigrateAsync();
        Assert.Empty((await Import(setup, false)).Errors);
        async Task<string[]> Order()
        {
            await using var read = Open();
            var modules = await read.Modules.AsNoTracking().OrderBy(m => m.Position).ToArrayAsync();
            Assert.Equal([1, 2], modules.Select(m => m.Position));
            return modules.Select(m => m.Title).ToArray();
        }

        await using var broken = Open(new FailAfterSave());
        await Assert.ThrowsAsync<IOException>(() => Import(broken));
        Assert.Empty(broken.ChangeTracker.Entries());
        Assert.Equal(["First", "Second"], await Order());

        // The first importer has already read its versions when the second one commits.
        await using var other = Open();
        await using var stale = Open(new BeforeSave(async () => Assert.Empty((await Import(other)).Errors)));
        Assert.NotEmpty((await Import(stale)).Errors);
        Assert.Equal(["Second", "First"], await Order());
        Assert.Equal(2, (await Import(broken)).SkippedLessons);
    }

    [Fact]
    public async Task Committed_import_and_cms_changes_converge_after_a_crash_and_lost_vector_acknowledgement()
    {
        await using var container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await using var redis = new ContainerBuilder("redis:7-alpine").WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379)).Build();
        await Task.WhenAll(container.StartAsync(), redis.StartAsync());
        var connection = container.GetConnectionString();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Redis"] = $"{redis.Hostname}:{redis.GetMappedPublicPort(6379)}"
        }).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddHybridCache();
        await using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<HybridCache>();
        await using var catalog = new CatalogCache(
            Options.Create(new CatalogCacheOptions { ConnectionString = config.GetConnectionString("Redis") }),
            cache, NullLogger<CatalogCache>.Instance);
        ContentDbContext Content(params IInterceptor[] interceptors) => new(
            new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(connection,
                s => s.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
                .AddInterceptors(interceptors).Options);
        AiDbContext Ai(params IInterceptor[] interceptors) => new(
            new DbContextOptionsBuilder<AiDbContext>().UseSqlServer(connection,
                s => s.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name))
                .AddInterceptors(interceptors).Options);
        Task<ImportSummaryReport> Import(ContentDbContext db, bool preview = false) =>
            new ContentImportEngine(new EfContentImportRepository(db, catalog),
                new TargetLanguageValidator(new LanguageRegistryReader(db, cache)), TimeProvider.System)
                .RunAsync(new Package(false), "", SpanishLanguageSeed.Code, dryRun: preview, publishImported: true);

        await using var content = Content();
        await using var ai = Ai();
        await content.Database.MigrateAsync();
        await ai.Database.MigrateAsync();
        var source = new CatalogOperations(content);
        var vectors = new TestVectors();
        async Task<ReindexResult> Restart(params IInterceptor[] interceptors)
        {
            await using var db = Ai(interceptors);
            return await new KnowledgeReindexHandler(source, new EfKnowledgeRepository(db), new Clock()).HandleAsync(default);
        }

        Assert.Empty((await Import(content, preview: true)).Errors);
        await using var failed = Content(new FailAfterSave());
        await Assert.ThrowsAsync<IOException>(() => Import(failed));
        Assert.Equal(0, (await Restart()).IndexedLessons);
        Assert.Empty((await Import(content)).Errors);
        Assert.Empty(await ai.KnowledgeChunks.ToListAsync());

        // Two replicas race the first insert. Only one can occupy position zero.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Restart(new BeforeSave(async () =>
            Assert.Equal(2, (await Restart()).IndexedLessons))));
        Assert.Equal(2, (await Restart()).IndexedLessons);
        var delivery = new KnowledgeVectorDelivery(new EfKnowledgeRepository(ai), vectors);
        await using (var broken = Ai(new BeforeSave(() => throw new IOException("lost acknowledgement"))))
            await Assert.ThrowsAsync<IOException>(() =>
                new KnowledgeVectorDelivery(new EfKnowledgeRepository(broken), vectors).DeliverAsync(null, default));
        Assert.Equal(2, vectors.Ids.Count);
        Assert.Equal(2, await delivery.DeliverAsync(null, default));
        Assert.Equal(2, vectors.Ids.Count);
        ai.ChangeTracker.Clear();
        var reader = new KnowledgeSearchReader(ai, source);
        var lesson = await content.Lessons.FirstAsync(l => l.Title == "First");
        var old = await ai.KnowledgeChunks.AsNoTracking().SingleAsync(c => c.LessonId == lesson.Id);
        lesson.Update("First", "", "Nuevotexto publicado", "", lesson.Position, PublicationStatus.Published, lesson.Version);
        await content.SaveChangesAsync();
        Assert.Empty(await reader.ResolveAsync([old.Id], "es", true, 1, default));
        await Restart();
        var current = Assert.Single(await reader.FullTextAsync("Nuevotexto", "es", false, 5, default));
        Assert.NotEqual(old.Id, current.ChunkId);
        vectors.RejectDelete = true;
        await Assert.ThrowsAsync<IOException>(() => delivery.DeliverAsync(null, default));
        vectors.RejectDelete = false;
        await delivery.DeliverAsync(null, default);
        Assert.DoesNotContain(old.Id, vectors.Ids);

        lesson.Update("First", "", "Nuevotexto publicado", "", lesson.Position, PublicationStatus.Draft, lesson.Version);
        await content.SaveChangesAsync();
        Assert.Equal(1, (await Restart()).ArchivedLessons);
        lesson.Update("First", "", "Nuevotexto publicado", "", lesson.Position, PublicationStatus.Published, lesson.Version);
        var course = await content.Courses.SingleAsync();
        course.UpdateMetadata("Renamed", "Test", Level.FromTrusted("CEFR", "B1"), "en", null, course.Version);
        await content.SaveChangesAsync();
        Assert.Equal(2, (await Restart()).IndexedLessons);
        Assert.Empty(await reader.FullTextAsync("Nuevotexto", "es", false, 5, default));
        Assert.Equal("B1", Assert.Single(await reader.FullTextAsync("Nuevotexto", "es", true, 5, default)).LevelCode);
        Assert.All(await ai.KnowledgeChunks.AsNoTracking().Where(c => c.IsActive).ToListAsync(),
            c => Assert.Equal("en", c.InstructionLocale));
        course.Archive(course.Version);
        await content.SaveChangesAsync();
        Assert.Empty(await reader.FullTextAsync("Nuevotexto", "es", true, 5, default));
        Assert.Equal(2, (await Restart()).ArchivedLessons);
        await using var retry = Ai();
        await new KnowledgeVectorDelivery(new EfKnowledgeRepository(retry), vectors).DeliverAsync(null, default);
        Assert.Empty(vectors.Ids);
        Assert.False(await retry.KnowledgeChunks.AnyAsync(c => c.IsActive || !c.VectorSynced));
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    private sealed class TestVectors : IKnowledgeVectorIndex
    {
        public HashSet<Guid> Ids { get; } = [];
        public bool RejectDelete { get; set; }
        public Task EnsureAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
        {
            Ids.UnionWith(chunks.Select(c => c.Id));
            return Task.CompletedTask;
        }
        public Task RemoveAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
        {
            if (RejectDelete) throw new IOException();
            Ids.ExceptWith(chunks.Select(c => c.Id));
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<KnowledgeChunk>>(chunks.Where(c => Ids.Contains(c.Id) != c.IsActive).ToArray());
        public Task<IReadOnlyList<Guid>> SearchAsync(string query, string language, bool premium, int limit, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<Guid>>(Ids.ToList());
    }

    private sealed class BeforeSave(Func<Task> compete) : SaveChangesInterceptor
    {
        private bool invoked;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!invoked)
            {
                invoked = true;
                await compete();
            }
            return result;
        }
    }

    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        private bool failed;

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result,
            CancellationToken cancellationToken = default)
        {
            if (failed) return ValueTask.FromResult(result);
            failed = true;
            throw new IOException("Simulated termination after staging module positions.");
        }
    }

    private sealed class Package(bool swap, string? cover = null) : IContentPackageReader
    {
        public string SourceName => "test";
        public Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(string path, string language, CancellationToken ct = default)
        {
            ImportedModuleInput Module(string name, int position) =>
                new(name, name, name, position, [new(name + "-lesson", name.ToLowerInvariant(), name, "", "Published theory for " + name, "", 1)]);
            return Task.FromResult<IReadOnlyList<ImportedCourseInput>>(
                [new("course", "test-course", language, "uk", "CEFR", "A1", "Test", "Test",
                    [Module("First", swap ? 2 : 1), Module("Second", swap ? 1 : 2)], CoverUrl: cover)]);
        }
    }
}
