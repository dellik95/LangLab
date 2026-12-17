using CommunityToolkit.VectorData.AzureCosmosDB;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Workflows;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Content.Contracts;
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

        public IAsyncEnumerable<IndexableLesson> ReadLessonsForIndexAsync(CancellationToken ct) =>
            ReadCandidateLessonsAsync(Documents.Select(d => d.LessonId).ToArray(), ct);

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
        public int Queries { get; private set; }
        public Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<KnowledgeChunk>>([]);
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
            ["Knowledge:EmbeddingDeployment"] = "text-embedding-3-small",
            ["Ai:AzureOpenAI:Endpoint"] = "https://embedding.example.invalid/"
        };
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddAiModule(configuration)
            .BuildServiceProvider(validateScopes: true);

        Assert.IsType<CosmosVectorStore>(services.GetRequiredService<VectorStore>());
        Assert.NotNull(services.GetRequiredService<IKnowledgeVectorIndex>());
    }

    [Fact]
    public async Task KnowledgeRetrieval_FindsExpectedSource_EnforcesVisibility_AndExcludesArchivedRevisions()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var vectors = new TestVectorIndex();
        var catalog = new TestCatalog();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString());
            builder.ConfigureServices(services => services
                .AddSingleton<IKnowledgeVectorIndex>(vectors)
                .AddSingleton<ILessonIndexSource>(catalog));
        });
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AiDbContext>();
        await db.Database.MigrateAsync();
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
        Assert.False(await db.AgentWorkflowRuns.AnyAsync());

        vectors.Hits = [hitsPremSubj[0].ChunkId, hitsFree[0].ChunkId, hitsFree[0].ChunkId];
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
}
