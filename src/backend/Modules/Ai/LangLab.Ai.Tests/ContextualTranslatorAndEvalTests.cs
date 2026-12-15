using LangLab.Identity.Contracts.Authorization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed partial class ContextualTranslatorAndEvalTests
{
    private sealed class TestEntitlements : IEntitlementChecker
    {
        public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EntitlementCheckResult(true, "test", "test", entitlementKey, "test"));
        public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task InvalidateCacheAsync(Guid userId) => Task.CompletedTask;
    }

    [GeneratedRegex(@"[\u0400-\u04FF]")]
    private static partial Regex CyrillicRegex();

    private sealed record TranslationActions(
        TranslateCommandHandler Translate,
        GetTranslationHistoryQueryHandler GetHistory,
        DeleteHistoryItemCommandHandler DeleteHistoryItem);

    private static async Task<(TranslationActions Handler, MockLlmProvider Provider, AiDbContext Db)> CreateTranslatorAsync()
    {
        var dbOptions = new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"Translator_{Guid.NewGuid():N}")
            .Options;

        var db = new AiDbContext(dbOptions);
        await db.Database.EnsureCreatedAsync();
        await AiAgentSeeder.SeedAsync(db);

        var options = new AiGatewayOptions
        {
            Provider = "Mock",
            Region = "swedencentral",
            EnforceEuResidency = true,
            DefaultMonthlyTokenLimit = 100_000,
            DefaultMonthlySpendCapUsd = 5.00m
        };

        var provider = new MockLlmProvider();
        var repo = new EfAiRepository(db);
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero));
        var runner = new AgentRunner(
            repo,
            provider,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance);

        var store = new TranslationStore(db, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var handler = new TranslationActions(
            new TranslateCommandHandler(new ResolveTranslationBatchCommandHandler(store, new TranslationGeneration([new AiTranslationProvider(runner, new TestEntitlements())], store, clock))),
            new GetTranslationHistoryQueryHandler(repo),
            new DeleteHistoryItemCommandHandler(repo));
        return (handler, provider, db);
    }

    [Fact]
    public async Task TranslateAsync_SupportsBothDirections_AndIsolatesHistoryPerOwner()
    {
        var (handler, provider, db) = await CreateTranslatorAsync();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();

        var ukToEs = await handler.Translate.HandleAsync(
            alice,
            new TranslateTextRequest("uk", "es", "Я зазвичай снідаю о 8-й годині, а потім йду на заняття.", "A1", RequestId: "t-1"),
            "trace-t-1");

        var res1 = Assert.IsType<TranslationResultDto>(ukToEs.Value);
        Assert.True(provider.LastRequestRequiredNativeSchema);
        Assert.Contains("Normalmente desayuno", res1.Translation);
        Assert.NotEmpty(res1.Explanation);
        Assert.NotEmpty(res1.RelatedExpressions);

        var esToUk = await handler.Translate.HandleAsync(
            alice,
            new TranslateTextRequest("es", "uk", "Quiero reservar una habitación para dos personas del 10 al 15 de julio.", "A2", RequestId: "t-2"),
            "trace-t-2");

        var res2 = Assert.IsType<TranslationResultDto>(esToUk.Value);
        Assert.Contains("забронювати", res2.Translation);
        Assert.Equal("uk", (await db.AiExecutionLogs.SingleAsync(x => x.TraceId == "trace-t-2")).TargetLanguage);

        var aliceHistory = await handler.GetHistory.HandleAsync(alice);
        var bobHistory = await handler.GetHistory.HandleAsync(bob);

        Assert.Equal(2, aliceHistory.Count);
        Assert.Empty(bobHistory);

        // Bob cannot delete Alice's translation entry
        var bobDelete = await handler.DeleteHistoryItem.HandleAsync(bob, res1.EntryId);
        Assert.IsType<DomainFailure>(bobDelete.Value);
    }

    [Fact]
    public async Task SemanticIdentity_ReusesAcrossRequestIdsAndProviderChanges_ButIsolatesPrivateInputs()
    {
        var (handler, provider, db) = await CreateTranslatorAsync();
        var user = Guid.NewGuid();
        var request = new TranslateTextRequest("es", "en", "  café  ");
        var first = Assert.IsType<TranslationResultDto>((await handler.Translate.HandleAsync(user, request, "first")).Value);
        var config = await db.Set<LangLab.Ai.Domain.Entities.TranslationProviderSettings>().SingleAsync(p => p.Name == "AI");
        config.Enabled = false;
        await db.SaveChangesAsync();
        var reused = Assert.IsType<TranslationResultDto>((await handler.Translate.HandleAsync(user,
            request with { Text = "cafe\u0301", RequestId = "second" }, "second")).Value);
        Assert.Equal(first.EntryId, reused.EntryId);
        Assert.True(reused.FromIdempotentCache);
        Assert.IsType<DomainFailure>((await handler.Translate.HandleAsync(Guid.NewGuid(), request, "other")).Value);
        Assert.IsType<DomainFailure>((await handler.Translate.HandleAsync(user, request with { Context = "restaurant" }, "context")).Value);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task PublishedLessonGeneration_IsShared_AndDoesNotExposePrivateEntries()
    {
        var (handler, provider, db) = await CreateTranslatorAsync();
        var request = new TranslateTextRequest("en", "es", "Good morning", "A1");
        var first = await handler.Translate.HandleAsync(Guid.NewGuid(), request, "lesson", publishedLessonText: true);
        var other = await handler.Translate.HandleAsync(Guid.NewGuid(), request, "other");
        Assert.Equal(Assert.IsType<TranslationResultDto>(first.Value).EntryId, Assert.IsType<TranslationResultDto>(other.Value).EntryId);
        Assert.Equal(Guid.Empty, (await db.TranslationEntries.SingleAsync()).UserId);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task TranslateAsync_RejectsEmptyTextAndUnsupportedLanguagePair()
    {
        var (handler, provider, _) = await CreateTranslatorAsync();
        var userId = Guid.NewGuid();

        var emptyRes = await handler.Translate.HandleAsync(userId, new TranslateTextRequest("uk", "es", "   "), "trace-empty");
        var emptyFail = Assert.IsType<DomainFailure>(emptyRes.Value);
        Assert.Equal(AiErrorCodes.TextRequired, Assert.IsType<ValidationFailure>(emptyFail.Value).Code);

        var badPairRes = await handler.Translate.HandleAsync(userId, new TranslateTextRequest("uk", "fr", "Привіт"), "trace-pair");
        var pairFail = Assert.IsType<DomainFailure>(badPairRes.Value);
        Assert.Equal(AiErrorCodes.InvalidLanguagePair, Assert.IsType<ValidationFailure>(pairFail.Value).Code);

        Assert.Equal(0, provider.CallCount);
    }

    [Fact]
    public async Task AiEvaluationRunner_GoldenDatasetEs_MeetsPassRateAndGeneratesReport()
    {
        var datasetPath = LocateDatasetPath("tests", "ai-eval", "datasets", "es", "translator.json");
        Assert.True(File.Exists(datasetPath), $"Golden dataset not found at {datasetPath}");

        var rawDataset = await File.ReadAllTextAsync(datasetPath);
        var dataset = JsonSerializer.Deserialize<EvalDataset>(rawDataset, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.True(dataset.Cases.Count >= 15, "Golden dataset must contain at least 15 cases.");

        var (handler, _, _) = await CreateTranslatorAsync();
        var evalUserId = Guid.NewGuid();
        var caseResults = new List<EvalCaseResult>();

        foreach (var item in dataset.Cases)
        {
            var outcome = await handler.Translate.HandleAsync(
                evalUserId,
                new TranslateTextRequest(
                    item.SourceLanguage,
                    item.TargetLanguage,
                    item.Text,
                    item.LevelCode,
                    InstructionLocale: item.InstructionLocale,
                    RequestId: $"eval-{item.Id}"),
                $"eval-trace-{item.Id}");

            if (outcome.Value is not TranslationResultDto dto)
            {
                caseResults.Add(new EvalCaseResult(item.Id, false, "Gateway returned failure"));
                continue;
            }

            var reasons = new List<string>();
            if (string.IsNullOrWhiteSpace(dto.Translation)) reasons.Add("Empty translation");
            if (string.IsNullOrWhiteSpace(dto.Explanation)) reasons.Add("Empty explanation");
            if (!dto.Translation.Contains(item.ExpectedTargetContains, StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add($"Expected translation to contain '{item.ExpectedTargetContains}'");
            }
            if (item.ExpectedExplanationScript == "cyrillic" && !CyrillicRegex().IsMatch(dto.Explanation))
            {
                reasons.Add("Explanation was not written in Ukrainian/Cyrillic");
            }
            if (item.ExpectedExplanationScript == "latin" && CyrillicRegex().IsMatch(dto.Explanation))
            {
                reasons.Add("English explanation leaked Cyrillic characters");
            }
            if (dto.RelatedExpressions.Count == 0) reasons.Add("No related expressions");

            caseResults.Add(new EvalCaseResult(item.Id, reasons.Count == 0, string.Join("; ", reasons)));
        }

        var passedCount = caseResults.Count(c => c.Passed);
        var passRate = (double)passedCount / caseResults.Count;

        // Write JSON & Markdown evaluation report artifact under tests/ai-eval/reports (gitignored/test output safe)
        var reportDir = Path.Combine(Path.GetTempPath(), "langlab-ai-eval-reports");
        Directory.CreateDirectory(reportDir);
        var report = new EvalReport(dataset.Dataset, dataset.TargetLanguage, caseResults.Count, passedCount, passRate, caseResults);
        await File.WriteAllTextAsync(
            Path.Combine(reportDir, "es-translator-report.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));

        Assert.True(
            passRate >= dataset.PassThreshold,
            $"AI evaluation pass-rate {passRate:P1} fell below threshold {dataset.PassThreshold:P1}. Failures: {string.Join(", ", caseResults.Where(c => !c.Passed).Select(c => $"{c.Id}:{c.FailureReason}"))}");
    }

    private static string LocateDatasetPath(params string[] segments)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine([dir.FullName, .. segments]);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        return Path.Combine(segments);
    }

    private sealed record EvalDataset(string Dataset, string TargetLanguage, string AgentKey, double PassThreshold, List<EvalCase> Cases);
    private sealed record EvalCase(string Id, string SourceLanguage, string TargetLanguage, string InstructionLocale, string LevelCode, string Text, string ExpectedTargetContains, string ExpectedExplanationScript);
    private sealed record EvalCaseResult(string Id, bool Passed, string FailureReason);
    private sealed record EvalReport(string Dataset, string TargetLanguage, int Total, int Passed, double PassRate, List<EvalCaseResult> Cases);
}
