using CommunityToolkit.VectorData.InMemory;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retrieval;
using LangLab.Ai.Infrastructure.Tokenization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class VectorStoreAndRagTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task VectorStoreKnowledgeIndex_FiltersUnauthorizedPremiumCloserMatch_AndSupportsCrudLifecycle()
    {
        var generator = new DeterministicKeywordEmbeddingGenerator();
        var store = new InMemoryVectorStore(new InMemoryVectorStoreOptions
        {
            EmbeddingGenerator = generator
        });

        var logger = new CapturingLogger<VectorStoreKnowledgeIndex>();
        var index = new VectorStoreKnowledgeIndex(
            store,
            Microsoft.Extensions.Options.Options.Create(new KnowledgeVectorStoreOptions { CollectionName = "knowledge_test_scope" }),
            Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
            {
                EmbeddingProvider = "Ollama",
                Ollama = new AiProviderOptions { EmbeddingDimensions = DeterministicKeywordEmbeddingGenerator.Dimensions }
            }),
            logger);

        var courseId = Guid.NewGuid();
        var publicLessonId = Guid.NewGuid();
        var premiumLessonId = Guid.NewGuid();
        var frenchLessonId = Guid.NewGuid();

        // Closer vector match is Premium (exact query wording), slightly weaker match is Public.
        var premiumCloser = KnowledgeChunk.Create(
            courseId, premiumLessonId, Guid.NewGuid(), "es", "uk", "A1", "Premium",
            "Ser vs Estar секрети", "Коли вживати ser замість estar у прихованих випадках ser estar.",
            "hash-prem", "[]", FixedNow);

        var publicAllowed = KnowledgeChunk.Create(
            courseId, publicLessonId, Guid.NewGuid(), "es", "uk", "A1", "Public",
            "Базові дієслова", "Різниця між ser і estar для початківців та локація.",
            "hash-pub", "[]", FixedNow);

        var frenchIsolated = KnowledgeChunk.Create(
            courseId, frenchLessonId, Guid.NewGuid(), "fr", "uk", "A1", "Public",
            "Etre et Avoir", "Коли вживати ser замість estar (французький тест ізоляції).",
            "hash-fr", "[]", FixedNow);

        Assert.Same(publicAllowed, Assert.Single(await index.FindDriftAsync([publicAllowed], default)));
        await index.EnsureAsync([premiumCloser, publicAllowed, frenchIsolated], CancellationToken.None);
        Assert.Empty(await index.FindDriftAsync([publicAllowed], default));
        Assert.True(logger.Messages.Count == 0, string.Join(" | ", logger.Messages));

        // 1. Free user (premium=false) requesting top=1 MUST receive allowed Public Spanish chunk, NEVER closer Premium or French chunk.
        var publicResults = await index.SearchAsync("Коли вживати ser замість estar?", "es", premium: false, limit: 1, CancellationToken.None);
        Assert.True(logger.Messages.Count == 0, string.Join(" | ", logger.Messages));
        Assert.NotEmpty(publicResults);
        Assert.Equal(publicAllowed.Id, publicResults[0]);
        Assert.DoesNotContain(premiumCloser.Id, publicResults);
        Assert.DoesNotContain(frenchIsolated.Id, publicResults);

        // 2. Premium user requesting Spanish CAN see closer Premium chunk first, still isolated from French.
        var premiumResults = await index.SearchAsync("Коли вживати ser замість estar?", "es", premium: true, limit: 2, CancellationToken.None);
        Assert.Contains(premiumCloser.Id, premiumResults);
        Assert.Equal(premiumCloser.Id, premiumResults[0]);
        Assert.DoesNotContain(frenchIsolated.Id, premiumResults);

        // 3. DeleteAsync removes deleted chunk cleanly and is idempotent on missing keys.
        await index.RemoveAsync([premiumCloser], CancellationToken.None);
        await index.RemoveAsync([premiumCloser], CancellationToken.None);
        var afterDelete = await index.SearchAsync("Коли вживати ser замість estar?", "es", premium: true, limit: 2, CancellationToken.None);
        Assert.DoesNotContain(premiumCloser.Id, afterDelete);
        Assert.Contains(publicAllowed.Id, afterDelete);
        publicAllowed.Deactivate(FixedNow);
        Assert.Same(publicAllowed, Assert.Single(await index.FindDriftAsync([publicAllowed], default)));
    }

    [Fact]
    public async Task KnowledgeRetrievalService_CombinesVectorAndLexicalViaHybridRrf_AndChunksOnBoundaries()
    {
        var dbOptions = new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"RagHybrid_{Guid.NewGuid():N}")
            .Options;
        await using var db = new AiDbContext(dbOptions);

        var generator = new DeterministicKeywordEmbeddingGenerator();
        var store = new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = generator });
        var vectorIndex = new VectorStoreKnowledgeIndex(
            store,
            Microsoft.Extensions.Options.Options.Create(new KnowledgeVectorStoreOptions { CollectionName = "knowledge_hybrid" }),
            Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
            {
                EmbeddingProvider = "Ollama",
                Ollama = new AiProviderOptions { EmbeddingDimensions = DeterministicKeywordEmbeddingGenerator.Dimensions }
            }),
            NullLogger<VectorStoreKnowledgeIndex>.Instance);

        var tokenCounter = new TiktokenTokenCounter();
        var repo = new EfKnowledgeRepository(db);
        var searchReader = new InMemoryHybridSearchReader(db);
        var service = new KnowledgeRetrievalService(
            repo,
            new FixedClock(FixedNow),
            searchReader,
            vectorIndex,
            tokenCounter);

        var lessonId = Guid.NewGuid();
        var longLessonText = string.Join("\n\n", Enumerable.Range(1, 10).Select(i =>
            $"Розділ {i}: Дієслово ser описує постійні характеристики, походження та професію. " +
            $"Дієслово estar вживається для тимчасових станів, настрою та розташування у просторі (приклад {i}: Madrid está en España)."));

        var createdChunks = await service.UpsertLessonAsync(new KnowledgeIndexDocument(
            Guid.NewGuid(), lessonId, Guid.NewGuid(), "es", "uk", "A1", "Public",
            "Ser vs Estar повний гід", longLessonText));

        Assert.True(createdChunks >= 2, "Long lesson must split cleanly into multiple token-budgeted chunks.");
        var activeChunks = await repo.GetActiveChunksByLessonAsync(lessonId);
        Assert.All(activeChunks, c =>
        {
            Assert.True(tokenCounter.CountTokens(c.ContentText) <= 240, "Each chunk must stay within token cap.");
            Assert.DoesNotMatch(@"^\s", c.ContentText);
        });

        var hits = await service.SearchAsync("ser vs estar розташування", "es", includePremium: false, topK: 3, useVectors: true);
        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal("es", h.TargetLanguage));
        Assert.Equal(hits.Count, hits.Select(h => h.ChunkId).Distinct().Count());
    }

    [Fact]
    public async Task AgentFrameworkChatProvider_DistinguishesTypedOutput_Refusal_Truncation_AndMalformedJson()
    {
        var tokenCounter = new TiktokenTokenCounter();
        Assert.True(tokenCounter.CountTokens("Hola, ¿cómo estás? Привіт, як справи?") > 5);

        var validJson = """
            {
              "translation": "Hola, ¿cómo estás?",
              "explanation": "Привіт, як справи? — базове дружнє привітання.",
              "examples": [],
              "grammarNotes": [],
              "pronunciationHint": "ола комо естас",
              "warnings": []
            }
            """;

        var okProvider = BuildProvider(new FakeOutcomeChatClient(validJson, ChatFinishReason.Stop, usage: null), tokenCounter);
        var okResult = await okProvider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest());
        Assert.NotNull(okResult.TypedOutput);
        Assert.Equal("Hola, ¿cómo estás?", okResult.TypedOutput!.Translation);
        Assert.True(okResult.InputTokens > 0);
        Assert.True(okResult.OutputTokens > 0);

        var refusedProvider = BuildProvider(new FakeOutcomeChatClient("", ChatFinishReason.ContentFilter, usage: null), tokenCounter);
        var refusedEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            refusedProvider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.Refused, refusedEx.Kind);

        var truncatedProvider = BuildProvider(new FakeOutcomeChatClient("{\"translation\":\"Ho", ChatFinishReason.Length, usage: null), tokenCounter);
        var truncatedEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            truncatedProvider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.Truncated, truncatedEx.Kind);

        var badJsonProvider = BuildProvider(new FakeOutcomeChatClient("not valid json at all", ChatFinishReason.Stop, usage: null), tokenCounter);
        var badJsonEx = await Assert.ThrowsAsync<AiProviderException>(() =>
            badJsonProvider.CompleteStructuredAsync<TranslationAgentOutput>(BuildRequest()));
        Assert.Equal(AiProviderErrorKind.InvalidOutput, badJsonEx.Kind);
    }

    private static AgentFrameworkChatProvider BuildProvider(IChatClient client, ITokenCounter tokenCounter)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = "Ollama",
            Ollama = new AiProviderOptions { Endpoint = "http://localhost:11434/v1", Model = "langlab-chat" }
        });
        return new AgentFrameworkChatProvider(client, options, new RuleBasedAiContentModerator(),
            new LangLabAiToolRegistry(), tokenCounter, new AiModelResolver(options), new AiRetryPolicy(options),
            NullLogger<AgentFrameworkChatProvider>.Instance);
    }

    private static AiProviderRequest BuildRequest() =>
        new(
            AgentKey: AiAgentKeys.Translator,
            Model: "langlab-chat",
            SystemPrompt: "You are a Spanish tutor.",
            UserPrompt: "Translate: Привіт",
            CorrelationId: "trace-typed-test",
            InstructionLocale: "uk",
            EnabledTools: [],
            Temperature: 0.2f,
            MaxOutputTokens: 256,
            RequireJsonObject: true);

    /// <summary>
    /// Deterministic keyword-based embedding generator for VectorStore unit tests.
    /// Produces normalized 4-dim vectors so cosine similarity cleanly reflects semantic overlap.
    /// </summary>
    private sealed class DeterministicKeywordEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public const int Dimensions = 4;

        public EmbeddingGeneratorMetadata Metadata { get; } = new("FakeKeywordEmbeddings", null, "fake-embed-4d", Dimensions);

        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var results = new GeneratedEmbeddings<Embedding<float>>();
            foreach (var text in values)
            {
                var lower = (text ?? string.Empty).ToLowerInvariant();
                float s0 = lower.Contains("ser") ? 1.0f : 0.05f;
                float s1 = lower.Contains("estar") ? 1.0f : 0.05f;
                float s2 = lower.Contains("прихованих") || lower.Contains("замість") ? 1.0f : 0.1f;
                float s3 = lower.Contains("локація") || lower.Contains("початківців") ? 0.8f : 0.05f;
                var norm = MathF.Sqrt(s0 * s0 + s1 * s1 + s2 * s2 + s3 * s3);
                results.Add(new Embedding<float>(new[] { s0 / norm, s1 / norm, s2 / norm, s3 / norm }));
            }

            return Task.FromResult(results);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType == typeof(EmbeddingGeneratorMetadata) ? Metadata : null;

        public void Dispose() { }
    }

    private sealed class CapturingLogger<T> : Microsoft.Extensions.Logging.ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= Microsoft.Extensions.Logging.LogLevel.Warning)
            {
                Messages.Add($"{formatter(state, exception)} :: {exception}");
            }
        }
    }

    private sealed class FakeOutcomeChatClient(string replyText, ChatFinishReason finishReason, UsageDetails? usage) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, replyText))
            {
                FinishReason = finishReason,
                Usage = usage
            };
            return Task.FromResult(response);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    [Fact]
    public async Task Restart_recovers_missing_vectors_and_obsolete_ids_after_an_empty_revision()
    {
        var options = new DbContextOptionsBuilder<AiDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var index = new UnreliableIndex();
        var lesson = Guid.NewGuid();
        var document = new KnowledgeIndexDocument(Guid.NewGuid(), lesson, Guid.NewGuid(), "es", "uk",
            "A1", "Public", "Verbs", "Aprendo los verbos españoles.");
        KnowledgeRetrievalService Writer(AiDbContext db) =>
            new(new EfKnowledgeRepository(db), new FixedClock(FixedNow), new InMemoryHybridSearchReader(db), index);
        await using (var db = new AiDbContext(options))
            await Assert.ThrowsAsync<IOException>(() => Writer(db).UpsertLessonAsync(document));
        await using (var db = new AiDbContext(options))
        {
            var delivery = new KnowledgeVectorDelivery(new EfKnowledgeRepository(db), index);
            Assert.Equal(1, await delivery.PreviewAsync(default));
            index.Fail = false;
            Assert.Equal(1, await delivery.DeliverAsync(null, default));
            var activeId = Assert.Single(index.Ids);
            index.Ids.Clear();
            Assert.Equal(1, (await delivery.ReconcilePageAsync(null, default)).Differences);
            Assert.Empty(index.Ids);
            await delivery.ReconcilePageAsync(null, default, repair: true);
            Assert.Equal(activeId, Assert.Single(index.Ids));
            Assert.Equal(0, (await delivery.ReconcilePageAsync(null, default)).Differences);
            index.Fail = true;
            await Assert.ThrowsAsync<IOException>(() => Writer(db).UpsertLessonAsync(document with { FullText = "" }));
            Assert.False(await db.KnowledgeChunks.AnyAsync(c => c.IsActive));
        }
        await using (var db = new AiDbContext(options))
        {
            index.Fail = false;
            Assert.Equal(0, await Writer(db).ArchiveLessonAsync(lesson));
            Assert.Empty(index.Ids);
            Assert.False(await db.KnowledgeChunks.AnyAsync(c => !c.VectorSynced));
        }
    }

    [Fact]
    public async Task Cold_start_repairs_following_pages_even_if_the_first_lesson_fails()
    {
        var options = new DbContextOptionsBuilder<AiDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var index = new UnreliableIndex { Fail = false };
        const int count = KnowledgeVectorDelivery.PageSize + 2;
        await using (var seed = new AiDbContext(options))
        {
            for (int i = 0; i < count; i++)
            {
                var chunk = KnowledgeChunk.Create(Guid.NewGuid(), Guid.NewGuid(), null, "es", "uk",
                    "A1", "Public", "Title", "Sample material", "hash", "[]", FixedNow);
                chunk.AcknowledgeVector();
                seed.Add(chunk);
            }
            await seed.SaveChangesAsync();
            index.UnavailableLesson = (await seed.KnowledgeChunks.OrderBy(c => c.Id).FirstAsync()).LessonId;
        }

        async Task<int> Restart(bool repair)
        {
            await using var db = new AiDbContext(options);
            var delivery = new KnowledgeVectorDelivery(new EfKnowledgeRepository(db), index,
                NullLogger<KnowledgeVectorDelivery>.Instance);
            Guid? after = null;
            int differences = 0;
            do
            {
                var audit = await delivery.ReconcilePageAsync(after, default, repair);
                differences += audit.Differences;
                after = audit.Next;
            } while (after != null);
            return differences;
        }

        Assert.Equal(count, await Restart(false));
        Assert.Empty(index.Ids);
        Assert.Equal(count, await Restart(true));
        Assert.Equal(count - 1, index.Ids.Count);
        index.UnavailableLesson = null;
        Assert.Equal(1, await Restart(true));
        Assert.Equal(0, await Restart(true));
        Assert.Equal(count, index.Ids.Count);
    }

    private sealed class UnreliableIndex : IKnowledgeVectorIndex
    {
        public HashSet<Guid> Ids { get; } = [];
        public bool Fail { get; set; } = true;
        public Guid? UnavailableLesson { get; set; }
        public Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<KnowledgeChunk>>(chunks.Where(c => Ids.Contains(c.Id) != c.IsActive).ToList());
        public Task EnsureAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
        {
            if (Fail || chunks.Any(c => c.LessonId == UnavailableLesson)) throw new IOException();
            Ids.UnionWith(chunks.Select(c => c.Id));
            return Task.CompletedTask;
        }
        public Task RemoveAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct)
        {
            if (Fail || chunks.Any(c => c.LessonId == UnavailableLesson)) throw new IOException();
            Ids.ExceptWith(chunks.Select(c => c.Id));
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<Guid>> SearchAsync(string query, string language, bool premium, int limit, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<Guid>>(Ids.ToList());
    }

    private sealed class InMemoryHybridSearchReader(AiDbContext db) : IKnowledgeSearchReader
    {
        public async Task<IReadOnlyList<KnowledgeSearchHitDto>> FullTextAsync(
            string query, string language, bool premium, int limit, CancellationToken ct)
        {
            var terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var candidates = await db.KnowledgeChunks.AsNoTracking()
                .Where(c => c.IsActive && c.TargetLanguage == language && (premium || c.Visibility == "Public"))
                .ToListAsync(ct);

            return candidates
                .Select(c => new
                {
                    Chunk = c,
                    Score = terms.Count(t => (c.Title + " " + c.ContentText).Contains(t, StringComparison.OrdinalIgnoreCase))
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Take(limit)
                .Select(x => new KnowledgeSearchHitDto(
                    x.Chunk.Id, x.Chunk.CourseId, x.Chunk.LessonId, x.Chunk.RevisionId,
                    x.Chunk.TargetLanguage, x.Chunk.LevelCode, x.Chunk.Title,
                    x.Chunk.ContentText.Length > 260 ? x.Chunk.ContentText[..260] + "..." : x.Chunk.ContentText,
                    x.Score))
                .ToArray();
        }

        public async Task<IReadOnlyList<KnowledgeSearchHitDto>> ResolveAsync(
            IReadOnlyList<Guid> rankedIds, string language, bool premium, int limit, CancellationToken ct)
        {
            var chunks = await db.KnowledgeChunks.AsNoTracking()
                .Where(c => rankedIds.Contains(c.Id) && c.IsActive && c.TargetLanguage == language && (premium || c.Visibility == "Public"))
                .ToDictionaryAsync(c => c.Id, ct);

            return rankedIds.Where(chunks.ContainsKey).Take(limit).Select((id, rank) =>
            {
                var c = chunks[id];
                return new KnowledgeSearchHitDto(
                    c.Id, c.CourseId, c.LessonId, c.RevisionId,
                    c.TargetLanguage, c.LevelCode, c.Title,
                    c.ContentText.Length > 260 ? c.ContentText[..260] + "..." : c.ContentText,
                    1d / (rank + 1));
            }).ToArray();
        }
    }
}
