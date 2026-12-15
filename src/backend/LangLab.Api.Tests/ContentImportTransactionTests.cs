extern alias Importer;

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
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class ContentImportTransactionTests
{
    [Fact]
    public async Task Reorder_rolls_back_after_first_save_and_rejects_a_stale_plan()
    {
        await using var container = OperatingSystem.IsWindows() ? null :
            new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        if (container != null) await container.StartAsync();
        var connection = container?.GetConnectionString() ??
            $@"Server=(localdb)\MSSQLLocalDB;Database=Import_{Guid.NewGuid():N};Integrated Security=true;TrustServerCertificate=true";
        ContentDbContext Open(params IInterceptor[] interceptors) => new(
            new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(connection,
                s => s.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
                .AddInterceptors(interceptors).Options);

        var services = new ServiceCollection();
        services.AddLogging().AddHybridCache();
        await using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<HybridCache>();
        var catalog = new CatalogCache(new ConfigurationBuilder().Build(), cache, NullLogger<CatalogCache>.Instance);
        Task<ImportSummaryReport> Import(ContentDbContext db, bool swap = true) =>
            new ContentImportEngine(new EfContentImportRepository(db, catalog),
                new TargetLanguageValidator(new LanguageRegistryReader(db, cache)), TimeProvider.System)
                .RunAsync(new Package(swap), "", SpanishLanguageSeed.Code, dryRun: false);

        await using var setup = Open();
        try
        {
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
        finally
        {
            if (container == null) await setup.Database.EnsureDeletedAsync();
        }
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

    private sealed class Package(bool swap) : IContentSourceAdapter
    {
        public string AdapterName => "test";
        public Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(string path, string language, CancellationToken ct = default)
        {
            ImportedModuleInput Module(string name, int position) =>
                new(name, name, name, position, [new(name + "-lesson", name.ToLowerInvariant(), name, "", "", "", 1)]);
            return Task.FromResult<IReadOnlyList<ImportedCourseInput>>(
                [new("course", "test-course", language, "uk", "CEFR", "A1", "Test", "Test",
                    [Module("First", swap ? 2 : 1), Module("Second", swap ? 1 : 2)])]);
        }
    }
}
