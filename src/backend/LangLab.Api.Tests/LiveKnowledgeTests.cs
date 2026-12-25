using LangLab.Ai.Infrastructure;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Infrastructure.Catalog;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Infrastructure;
using LangLab.Knowledge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
[Trait(TestCategories.LiveProvider, TestCategories.Required)]
public sealed class LiveKnowledgeTests(ITestOutputHelper output)
{
    private sealed class LocalCatalogFactAttribute : FactAttribute
    {
        public LocalCatalogFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LANGLAB_KNOWLEDGE_TEST_SQL")))
                Skip = "Requires a published local catalog and Ollama.";
        }
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }

    [LocalCatalogFact]
    public async Task Ollama_candidates_and_hybrid_citations_resolve_to_current_spanish_lessons()
    {
        var connection = Environment.GetEnvironmentVariable("LANGLAB_KNOWLEDGE_TEST_SQL")!;
        using var config = new ConfigurationManager
        {
            ["ConnectionStrings:DefaultConnection"] = connection,
            ["Knowledge:Provider"] = "InMemory",
            ["AI:EmbeddingProvider"] = "Ollama",
            ["AI:Ollama:Endpoint"] = "http://localhost:11434/v1",
            ["AI:Ollama:EmbeddingDimensions"] = "768",
            ["AI:Ollama:EmbeddingModel"] = "langlab-embed"
        };
        await using var services = new ServiceCollection().AddLogging().AddAiModule(config).AddKnowledgeModule(config).BuildServiceProvider();
        await using var ai = new KnowledgeDbContext(new DbContextOptionsBuilder<KnowledgeDbContext>().UseSqlServer(connection).Options);
        await using var content = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(connection).Options);
        var index = services.GetRequiredService<IKnowledgeVectorIndex>();
        var tokens = services.GetRequiredService<ITokenCounter>();
        var repo = new KnowledgeRepository(ai);
        var reader = new KnowledgeSearchReader(ai, new CatalogOperations(content), tokens);
        var retrieval = new KnowledgeRetrievalService(repo, new Clock(), reader, index, tokens);
        // Only populate the private in-process store. Never acknowledge or change the supplied database.
        Guid? cursor = null;
        do
        {
            var page = await repo.ReadVectorPageAsync(cursor, KnowledgeVectorDelivery.PageSize, default);
            await index.EnsureAsync(page.Where(c => c.IsActive).ToArray(), default);
            cursor = page.Count < KnowledgeVectorDelivery.PageSize ? null : page[^1].Id;
        } while (cursor != null);

        var lessons = await (from course in content.Courses.AsNoTracking()
                             from module in course.Modules
                             from lesson in module.Lessons
                             select new { lesson.Id, lesson.PublishedRevisionId, lesson.Slug, course.LevelCode }).ToListAsync();
        const int limit = 5;
        int vectorHits = 0;
        foreach (var (level, slug, query) in new[]
        {
            ("A1", "lesson-01-alphabet-vowels", "Іспанський алфавіт і голосні"),
            ("A1", "lesson-34-transport-tickets-hotel", "Як купити квиток на поїзд і забронювати номер у готелі?"),
            ("A2", "lesson-17", "Pretérito perfecto compuesto"),
            ("B1", "lesson-b1-turista-pluscuamperfecto", "Pretérito Pluscuamperfecto"),
            ("B1", "lesson-b1-mensajes-telefono", "телефонний етикет")
        })
        {
            var expected = lessons.Single(l => l.LevelCode == level && l.Slug == slug);
            var paid = level == "B1";
            var lexical = await reader.FullTextAsync(query, "es", paid, limit, default);
            var ids = await index.SearchAsync(query, "es", paid, limit, default);
            var vector = await reader.ResolveAsync(ids, "es", paid, limit, default);
            var hybrid = await retrieval.SearchAsync(query, "es", paid, limit, useVectors: true, requireEvidence: true);
            int Rank(IEnumerable<KnowledgeSearchHitDto> hits) =>
                hits.Select(h => h.LessonId).ToList().IndexOf(expected.Id) + 1;
            output.WriteLine($"{level} {slug} lexical={Rank(lexical)} vector={Rank(vector)} hybrid={Rank(hybrid)}");
            if (Rank(vector) > 0) vectorHits++;
            var hit = Assert.Single(hybrid, h => h.LessonId == expected.Id);
            Assert.Equal(expected.PublishedRevisionId, hit.RevisionId);
            var hash = await ai.KnowledgeChunks.Where(c => c.Id == hit.ChunkId).Select(c => c.TextHash).SingleAsync();
            output.WriteLine($"Source revision={hit.RevisionId} chunk={hash[..12]}");
            if (paid)
                Assert.DoesNotContain(await retrieval.SearchAsync(query, "es", false, limit, useVectors: true),
                    h => h.LessonId == expected.Id);
        }
        Assert.True(vectorHits > 0);
        Assert.Empty(await retrieval.SearchAsync("nonexistentzzz", "es", true, useVectors: true, requireEvidence: true));
        Assert.DoesNotContain(await retrieval.SearchAsync("Pretérito", "fr", true, useVectors: true), h => h.TargetLanguage != "fr");
    }
}
