using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using CommunityToolkit.VectorData.AzureCosmosDB;
using LangLab.Ai.Application.Features.Workflows;
using LangLab.Ai.Infrastructure;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Content.Contracts;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Entities;
using LangLab.Knowledge.Infrastructure;
using LangLab.Knowledge.Infrastructure.Options;
using LangLab.Knowledge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.VectorData;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class KnowledgeRetrievalTests
{
    private sealed class TestCatalog : ILessonIndexSource
    {
        public List<KnowledgeIndexDocument> Documents { get; } = [];
        public bool Interrupted { get; set; }
        public Action? AfterScan { get; set; }

        public IAsyncEnumerable<IndexableLesson> ReadLessonsForIndexAsync(CancellationToken ct) => ReadAllAsync(ct);

        private async IAsyncEnumerable<IndexableLesson> ReadAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var item in ReadCandidateLessonsAsync(Documents.Select(d => d.LessonId).ToArray(), ct))
                yield return item;
            if (Interrupted) throw new IOException("Last page unavailable");
            AfterScan?.Invoke();
        }

        public async IAsyncEnumerable<IndexableLesson> ReadCandidateLessonsAsync(Guid[] lessonIds,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Yield();
            foreach (var doc in Documents.Where(d => lessonIds.Contains(d.LessonId)))
            {
                ct.ThrowIfCancellationRequested();
                yield return new IndexableLesson(doc.CourseId, doc.LessonId, doc.RevisionId, doc.TargetLanguage,
                    doc.InstructionLocale, doc.LevelCode, true, doc.Visibility, doc.Title, doc.FullText);
            }
        }
    }

    private sealed class TestVectorIndex : IKnowledgeVectorIndex
    {
        public Guid[] Hits { get; set; } = [];
        public bool Unavailable { get; set; }
        public int Queries { get; private set; }
        public Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
            => Unavailable ? throw new IOException() :
                Task.FromResult<IReadOnlyList<KnowledgeChunk>>(chunks.Where(c => c.IsActive).ToArray());
        public Task EnsureAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct) => Task.CompletedTask;
        public Task RemoveAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<Guid>> SearchAsync(string query, string language, bool premium, int limit, CancellationToken ct)
        {
            Queries++;
            return Task.FromResult<IReadOnlyList<Guid>>(Hits);
        }
    }

    [Fact]
    public async Task CosmosConnectorCanResolveTheConfiguredCollectionWithoutCloudCredentials()
    {
        // Exercise the real AI registrations without starting SQL-backed hosted workers.
        using var configuration = new ConfigurationManager
        {
            ["Knowledge:CosmosEndpoint"] = "https://cosmos.example.invalid/",
            ["AI:EmbeddingProvider"] = "AzureAI",
            ["AI:AzureAI:EmbeddingDimensions"] = "1536",
            ["AI:AzureAI:EmbeddingModel"] = "text-embedding-3-small",
            ["AI:AzureAI:Endpoint"] = "https://embedding.example.invalid/"
        };
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddAiModule(configuration)
            .AddKnowledgeModule(configuration)
            .BuildServiceProvider(validateScopes: true);

        Assert.False(services.GetRequiredService<Microsoft.Extensions.Options.IOptions<KnowledgeVectorStoreOptions>>().Value.RepairIndexDrift);
        Assert.IsType<CosmosVectorStore>(services.GetRequiredService<VectorStore>());
        Assert.NotNull(services.GetRequiredService<IKnowledgeVectorIndex>());
    }

    [Fact]
    public async Task KnowledgeRetrieval_FindsExpectedSource_EnforcesVisibility_AndExcludesArchivedRevisions()
    {
        await using var sql = TestContainers.CreateSqlServer();
        await sql.StartAsync();
        var vectors = new TestVectorIndex();
        var catalog = new TestCatalog();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString());
            builder.UseSetting("Knowledge:SyncCatalog", "false");
            builder.ConfigureServices(services => services
                .AddSingleton<IKnowledgeVectorIndex>(vectors)
                .AddSingleton<ILessonIndexSource>(catalog));
        });
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<KnowledgeDbContext>();
        var aiDb = services.GetRequiredService<AiDbContext>();
        await db.Database.MigrateAsync();
        await aiDb.Database.MigrateAsync();
        var svc = services.GetRequiredService<KnowledgeRetrievalService>();

        var courseId = Guid.NewGuid();
        var publicLessonId = Guid.NewGuid();
        var premiumLessonId = Guid.NewGuid();
        var revId = Guid.NewGuid();

        catalog.Documents.Add(new KnowledgeIndexDocument(
            courseId, publicLessonId, revId, "es", "uk", "A1", "Public",
            "Ser vs Estar Basics",
            "Use ser for permanent identity and professions. Use estar for location and temporary emotions like estoy cansado."));

        catalog.Documents.Add(new KnowledgeIndexDocument(
            courseId, premiumLessonId, Guid.NewGuid(), "es", "uk", "B2", "Premium",
            "Subjunctive Advanced Triggers",
            "El subjuntivo is triggered by doubt, wishes, and emotions such as espero que vengas."));

        foreach (var document in catalog.Documents) await svc.UpsertLessonAsync(document);

        // Free user finds public Ser vs Estar with exact revisionId, does NOT see Premium subjunctive
        var hitsFree = await svc.SearchAsync("ser estar location", "es", includePremium: false);
        Assert.Single(hitsFree);
        Assert.Equal(publicLessonId, hitsFree[0].LessonId);
        Assert.Equal(revId, hitsFree[0].RevisionId);

        var hitsFreeSubj = await svc.SearchAsync("subjuntivo espero", "es", includePremium: false);
        Assert.Empty(hitsFreeSubj);

        // Premium user sees Premium chunk
        var hitsPremSubj = await svc.SearchAsync("subjuntivo espero", "es", includePremium: true);
        Assert.Single(hitsPremSubj);

        var coordinator = services.GetRequiredService<AgentWorkflowCoordinator>();
        var result = await coordinator.ExecuteExplainAndPracticeAsync(Guid.NewGuid(), false,
            new("ser estar location", "es", "en", "A1"), "test", default, allowGeneration: false);
        var search = Assert.IsType<ExplainAndPracticeWorkflowResponse>(result.Value);
        Assert.Equal("SearchOnly", search.Status);
        Assert.Single(search.CitedSources);
        Assert.Equal(0, search.TotalTokensUsed);
        Assert.Empty(search.Steps);
        Assert.Equal(0, vectors.Queries);
        Assert.False(await aiDb.AgentWorkflowRuns.AnyAsync());

        vectors.Hits = [hitsPremSubj[0].ChunkId, hitsFree[0].ChunkId, hitsFree[0].ChunkId];
        var unrelated = await coordinator.ExecuteExplainAndPracticeAsync(Guid.NewGuid(), true,
            new("unrelated", "es", "uk", "B2"), "test", default, allowGeneration: true);
        var empty = Assert.IsType<ExplainAndPracticeWorkflowResponse>(unrelated.Value);
        Assert.Empty(empty.CitedSources);
        Assert.Empty(empty.ExplanationReply);
        Assert.Empty(empty.Steps);
        Assert.Equal(0, empty.TotalTokensUsed);
        var scoped = await svc.SearchAsync("unrelated", "es", false, useVectors: true);
        Assert.Equal(publicLessonId, Assert.Single(scoped).LessonId);
        Assert.Equal(1, vectors.Queries);

        await db.KnowledgeChunks.Where(c => c.Id == hitsFree[0].ChunkId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.ContentText, "unrelated text"));
        db.ChangeTracker.Clear();
        Assert.Empty(await svc.SearchAsync("unrelated", "es", false, useVectors: true));
        await svc.UpsertLessonAsync(catalog.Documents[0]);
        Assert.Single(await svc.SearchAsync("ser estar location", "es", false));

        // Archiving lesson immediately excludes it from search (#56 [X07])
        await svc.ArchiveLessonAsync(publicLessonId);
        var hitsAfterArchive = await svc.SearchAsync("ser estar location", "es", includePremium: true);
        Assert.Empty(hitsAfterArchive);
        Assert.Empty(await svc.SearchAsync("ser estar location", "es", false, useVectors: true));
    }

    [Theory]
    [InlineData("Auto", false, true)]
    [InlineData("InMemory", false, true)]
    [InlineData("CosmosNoSql", true, true)]
    [InlineData("CosmosNoSql", false, false)]
    public async Task Drift_repair_is_automatic_for_ephemeral_stores_and_opt_in_for_persistent_stores(
        string provider, bool repair, bool expected)
    {
        using var config = new ConfigurationManager
        {
            ["Knowledge:Provider"] = provider,
            ["Knowledge:RepairIndexDrift"] = repair.ToString(),
            ["Knowledge:CosmosEndpoint"] = provider == "CosmosNoSql" ? "https://cosmos.example.invalid/" : null,
            ["AI:EmbeddingProvider"] = "Ollama",
            ["AI:Ollama:EmbeddingDimensions"] = "768",
            ["AI:Ollama:Endpoint"] = "http://localhost:11434/v1",
            ["AI:Ollama:EmbeddingModel"] = "test"
        };
        await using var services = new ServiceCollection().AddLogging().AddAiModule(config).AddKnowledgeModule(config).BuildServiceProvider();
        Assert.Equal(expected, services.GetRequiredService<Microsoft.Extensions.Options.IOptions<KnowledgeVectorStoreOptions>>().Value.RepairIndexDrift);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    }

    [Fact]
    public async Task Report_is_read_only_and_recovery_rereads_content_only_after_a_complete_scan()
    {
        await using var sql = TestContainers.CreateSqlServer();
        await sql.StartAsync();
        var options = new DbContextOptionsBuilder<KnowledgeDbContext>().UseSqlServer(sql.GetConnectionString()).Options;
        await using var db = new KnowledgeDbContext(options);
        await db.Database.MigrateAsync();
        var repo = new KnowledgeRepository(db);
        var catalog = new TestCatalog();
        var clock = new Clock();
        var vectors = new TestVectorIndex();
        var diagnostics = new KnowledgeDiagnostics(new(catalog, repo), repo, clock,
            NullLogger<KnowledgeDiagnostics>.Instance, vectors);
        Assert.Empty((await diagnostics.ReadAsync(default)).Coverage);
        var course = Guid.NewGuid();
        var documents = Enumerable.Range(0, 116).Select(i => new KnowledgeIndexDocument(
            course, Guid.NewGuid(), Guid.NewGuid(), "es", "uk", i < 36 ? "A1" : i < 66 ? "A2" : "B1",
            i < 66 ? "Public" : "Premium", "Shared title", $"Private lesson content {i}")).ToArray();
        catalog.Documents.AddRange(documents.Take(90));
        Assert.Equal(90, (await diagnostics.ReadAsync(default)).Coverage.Sum(g => g.Missing));
        var writer = new KnowledgeRetrievalService(repo, clock, new KnowledgeSearchReader(db, catalog));
        foreach (var doc in documents.Skip(42).Take(24).Concat(documents.Skip(79)))
            await writer.UpsertLessonAsync(doc);
        // Keep 24 A2, 11 B1 and 26 hidden. Eight indexed lessons have outdated metadata.
        for (var i = 42; i < 50; i++) catalog.Documents[i] = documents[i] with { InstructionLocale = "en" };
        clock.UtcNow += TimeSpan.FromMinutes(5);
        var before = await diagnostics.ReadAsync(default);
        Assert.Equal([36, 30, 24], before.Coverage.Select(g => g.Published));
        Assert.Equal([36, 6, 13], before.Coverage.Select(g => g.Missing));
        Assert.Equal(8, before.Coverage.Sum(g => g.MetadataMismatch));
        Assert.Equal(26, before.Coverage.Sum(g => g.Extra));
        Assert.Equal(61, before.MissingOrStaleVectors);
        Assert.Equal(TimeSpan.FromMinutes(5), before.OldestPendingAge);
        Assert.DoesNotContain("Private lesson content", System.Text.Json.JsonSerializer.Serialize(before));
        var snapshot = System.Text.Json.JsonSerializer.Serialize(before);
        Assert.Equal(snapshot, System.Text.Json.JsonSerializer.Serialize(await diagnostics.ReadAsync(default)));
        Assert.False(db.ChangeTracker.HasChanges());
        vectors.Unavailable = true;
        Assert.Null((await diagnostics.ReadAsync(default)).MissingOrStaleVectors);

        var reindex = new KnowledgeReindexHandler(catalog, repo, clock);
        catalog.Interrupted = true;
        await Assert.ThrowsAsync<IOException>(() => reindex.HandleAsync(default));
        Assert.Equal(61, await db.KnowledgeChunks.CountAsync());
        catalog.Interrupted = false;
        catalog.AfterScan = () => catalog.Documents[0] = documents[0] with { FullText = "¡Hola!" };
        Assert.Equal(90, (await reindex.HandleAsync(default)).IndexedLessons);
        Assert.Equal("¡Hola!", (await db.KnowledgeChunks.SingleAsync(c =>
            c.LessonId == documents[0].LessonId && c.IsActive)).ContentText);
        var total = await db.KnowledgeChunks.CountAsync();
        await reindex.HandleAsync(default);
        Assert.Equal(total, await db.KnowledgeChunks.CountAsync());
        Assert.Equal(90, await db.KnowledgeChunks.CountAsync(c => c.IsActive));
        Assert.All((await diagnostics.ReadAsync(default)).Coverage,
            g => Assert.Equal(0, g.Extra + g.Missing + g.Stale + g.Duplicates));
    }
}
