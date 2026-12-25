using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class ContextualTranslatorAndEvalTests
{
    [GeneratedRegex(@"[\u0400-\u04FF]")]
    private static partial Regex CyrillicRegex();

    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
    private sealed class TestEntitlements : IEntitlementChecker
    {
        public string Plan { get; set; } = LangLab.BuildingBlocks.Domain.Constants.PlanCodes.Pro;
        public Task<EntitlementCheckResult> CheckAsync(Guid userId, string entitlementKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EntitlementCheckResult(PlanEntitlementMatrix.ResolveEntitlements(Plan)[entitlementKey],
                Plan, LangLab.BuildingBlocks.Domain.Constants.PlanCodes.GetDisplayName(Plan), entitlementKey, PlanEntitlementMatrix.GetRequiredPlanDisplayName(entitlementKey)));
        public Task<UserEntitlementSnapshot> GetUserEntitlementsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new UserEntitlementSnapshot(userId, Plan, LangLab.BuildingBlocks.Domain.Constants.PlanCodes.GetDisplayName(Plan),
                PlanEntitlementMatrix.ResolveEntitlements(Plan)));
        public Task InvalidateCacheAsync(Guid userId) => Task.CompletedTask;
    }

    private sealed class Registry : ILanguageRegistryReader, IUserSessionAccessor
    {
        public UserSessionContext Current => UserSessionContext.AnonymousDefault;
        public LanguageProfileDto Spanish { get; set; } = new("es", "es-ES", "Español",
            new Dictionary<string, string>(), true, "CEFR", "ltr", "", [], "", "", "es");

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<LanguageProfileDto>>([Spanish]);
        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default)
            => Task.FromResult(code == "es" ? Spanish : null);
    }

    private sealed record TranslationActions(
        IContextualTranslator Translate,
        GetTranslationHistoryQueryHandler GetHistory,
        DeleteHistoryItemCommandHandler DeleteHistoryItem,
        AiGatewayOptions Options,
        TestEntitlements Access,
        Registry Registry);

    private static async Task<(TranslationActions Handler, MockLlmProvider Provider, TranslationDbContext Db, AiDbContext AiDb)> CreateTranslatorAsync()
    {
        var trDb = new TranslationDbContext(new DbContextOptionsBuilder<TranslationDbContext>().UseInMemoryDatabase($"Tr_{Guid.NewGuid():N}").Options);
        await trDb.Database.EnsureCreatedAsync();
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
            DefaultMonthlySpendCapUsd = 5.00m
        };

        var provider = new MockLlmProvider();
        var repo = new AiRepository(db);
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero));
        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 },
            repo,
            provider,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var translatorAgent = new AiTranslatorAgent(runner, repo, options, new AiChatStatus(true, false));
        var store = new TranslationStore(trDb, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()),
            Microsoft.Extensions.Options.Options.Create(new TranslationOptions()));
        var registry = new Registry();
        var access = new TestEntitlements();
        var policy = new TranslationPolicy(registry, access, translatorAgent, registry);
        var generation = new TranslationGeneration([new AiTranslationProvider(translatorAgent, access, clock)], store, clock, policy);
        var handler = new TranslationActions(
            new ResolveTranslationBatchCommandHandler(store, policy, generation, clock),
            new GetTranslationHistoryQueryHandler(store),
            new DeleteHistoryItemCommandHandler(store), options, access, registry);
        return (handler, provider, trDb, db);
    }

    [Fact]
    public async Task TranslateAsync_SupportsBothDirections_AndIsolatesHistoryPerOwner()
    {
        var (handler, provider, db, aiDb) = await CreateTranslatorAsync();
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();

        var ukToEs = await handler.Translate.TranslateAsync(
            alice,
            new TranslateTextRequest("uk", "es", "Я зазвичай снідаю о 8-й годині, а потім йду на заняття.", "A1", RequestId: "t-1", Operation: TranslationOperations.Explain),
            "trace-t-1");

        var res1 = Assert.IsType<TranslationResultDto>(ukToEs.Value);
        Assert.True(provider.LastRequestRequiredNativeSchema);
        Assert.Contains("Normalmente desayuno", res1.Translation);
        Assert.NotEmpty(res1.Explanation);
        Assert.NotEmpty(res1.RelatedExpressions);

        var esToUk = await handler.Translate.TranslateAsync(
            alice,
            new TranslateTextRequest("es", "uk", "Quiero reservar una habitación para dos personas del 10 al 15 de julio.", "A2", RequestId: "t-2", Operation: TranslationOperations.Explain),
            "trace-t-2");

        var res2 = Assert.IsType<TranslationResultDto>(esToUk.Value);
        Assert.Contains("забронювати", res2.Translation);
        Assert.Equal("uk", (await aiDb.AiExecutionLogs.SingleAsync(x => x.TraceId == "trace-t-2")).TargetLanguage);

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
        var (handler, provider, db, aiDb) = await CreateTranslatorAsync();
        var user = Guid.NewGuid();
        var request = new TranslateTextRequest("es", "en", "  café  ", Operation: TranslationOperations.Explain);
        var first = Assert.IsType<TranslationResultDto>((await handler.Translate.TranslateAsync(user, request, "first")).Value);
        var config = await db.Set<LangLab.Translation.Domain.Entities.TranslationProviderSettings>().SingleAsync(p => p.Name == "AI");
        config.Enabled = false;
        await db.SaveChangesAsync();
        var reused = Assert.IsType<TranslationResultDto>((await handler.Translate.TranslateAsync(user,
            request with { Text = "cafe\u0301", RequestId = "second" }, "second")).Value);
        Assert.Equal(first.EntryId, reused.EntryId);
        Assert.True(reused.FromIdempotentCache);
        Assert.IsType<DomainFailure>((await handler.Translate.TranslateAsync(Guid.NewGuid(), request, "other")).Value);
        Assert.IsType<DomainFailure>((await handler.Translate.TranslateAsync(user, request with { Context = "restaurant" }, "context")).Value);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task Changing_the_registered_target_variant_invalidates_AI_output()
    {
        var (handler, provider, _, _) = await CreateTranslatorAsync();
        var user = Guid.NewGuid();
        var request = new TranslateTextRequest("en", "es", "Good morning", Operation: TranslationOperations.Explain);
        async Task<Guid> Resolve() => Assert.IsType<TranslationResultDto>(
            (await handler.Translate.TranslateAsync(user, request, "variant")).Value).EntryId;

        var first = await Resolve();
        handler.Registry.Spanish = handler.Registry.Spanish with { DefaultVariant = "es-MX" };
        var changed = await Resolve();
        Assert.NotEqual(first, changed);
        Assert.Equal(changed, await Resolve());
        Assert.Equal(2, provider.CallCount);
    }

    [Fact]
    public async Task Lesson_and_prompt_revisions_isolate_private_AI_entries_and_check_access_on_reuse()
    {
        var (handler, provider, db, aiDb) = await CreateTranslatorAsync();
        var user = Guid.NewGuid();
        var request = new TranslateTextRequest("en", "es", "Good morning", "A1", Operation: TranslationOperations.Explain);
        var lesson = new LessonTranslationScope(Guid.NewGuid(), 1, Guid.NewGuid());
        async Task<Guid> Resolve(Guid owner, LessonTranslationScope scope) =>
            Assert.IsType<TranslationResultDto>((await handler.Translate.TranslateAsync(owner, request, "test", lesson: scope)).Value).EntryId;
        var first = await Resolve(user, lesson);
        Assert.Equal(first, await Resolve(user, lesson));
        Assert.NotEqual(first, await Resolve(Guid.NewGuid(), lesson));
        Assert.NotEqual(first, await Resolve(user, lesson with { Version = 2 }));
        Assert.NotEqual(first, await Resolve(user, lesson with { RevisionId = Guid.NewGuid() }));
        var agent = await aiDb.Set<LangLab.Ai.Domain.Entities.AgentVersion>().SingleAsync(a => a.IsActive && a.AgentKey == AiAgentKeys.Translator);
        handler.Options.Agents[AiAgentKeys.Translator] = new AgentOverrideConfig { SystemPromptTemplate = agent.SystemPromptTemplate + " Use short examples." };
        Assert.NotEqual(first, await Resolve(user, lesson));
        handler.Access.Plan = "free";
        var denied = await handler.Translate.TranslateAsync(user, request, "denied", lesson: lesson);
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(denied.Value).Value);
        Assert.False(await db.TranslationEntries.AnyAsync(e => e.UserId == Guid.Empty));
        Assert.Equal(5, provider.CallCount);
    }

    [Theory]
    [InlineData("plain", null)]
    [InlineData("plain", "El banco central")]
    [InlineData("contextual", null)]
    [InlineData("unknown", null)]
    public async Task Invalid_or_basic_request_never_runs_AI(string operation, string? context)
    {
        var (handler, provider, db, aiDb) = await CreateTranslatorAsync();
        var input = new TranslateTextRequest("es", "uk", "banco", Context: context, Operation: operation);
        var outcome = await handler.Translate.TranslateAsync(Guid.NewGuid(), input, "no-ai");
        Assert.IsType<DomainFailure>(outcome.Value);
        Assert.Equal(0, provider.CallCount);
        Assert.Empty(await db.TranslationEntries.ToArrayAsync());
    }

    [Fact]
    public async Task Contextual_and_explanation_results_are_distinct_for_the_same_word()
    {
        var (handler, provider, _, _) = await CreateTranslatorAsync();
        var user = Guid.NewGuid();
        var input = new TranslateTextRequest("es", "uk", "banco", Context: "Me senté en un banco del parque.",
            Operation: TranslationOperations.Contextual);
        async Task<TranslationResultDto> Resolve(TranslateTextRequest request) =>
            Assert.IsType<TranslationResultDto>((await handler.Translate.TranslateAsync(user, request, "context")).Value);
        var bench = await Resolve(input);
        Assert.Empty(bench.Explanation);
        Assert.Equal(bench.EntryId, (await Resolve(input)).EntryId);
        Assert.NotEqual(bench.EntryId, (await Resolve(input with { Context = "Deposité dinero en el banco." })).EntryId);
        var explanation = await Resolve(input with { Operation = TranslationOperations.Explain });
        Assert.NotEmpty(explanation.Explanation);
        Assert.NotEqual(bench.EntryId, explanation.EntryId);
        Assert.Equal(3, provider.CallCount);
    }

    [Fact]
    public async Task TranslateAsync_RejectsEmptyTextAndUnsupportedLanguagePair()
    {
        var (handler, provider, _, _) = await CreateTranslatorAsync();
        var userId = Guid.NewGuid();

        var emptyRes = await handler.Translate.TranslateAsync(userId, new TranslateTextRequest("uk", "es", "   "), "trace-empty");
        var emptyFail = Assert.IsType<DomainFailure>(emptyRes.Value);
        Assert.Equal(TranslationErrorCodes.TextRequired, Assert.IsType<ValidationFailure>(emptyFail.Value).Code);

        var badPairRes = await handler.Translate.TranslateAsync(userId, new TranslateTextRequest("uk", "fr", "Привіт"), "trace-pair");
        var pairFail = Assert.IsType<DomainFailure>(badPairRes.Value);
        Assert.Equal(TranslationErrorCodes.InvalidLanguagePair, Assert.IsType<ValidationFailure>(pairFail.Value).Code);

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

        var (handler, _, _, _) = await CreateTranslatorAsync();
        var evalUserId = Guid.NewGuid();
        var caseResults = new List<EvalCaseResult>();

        foreach (var item in dataset.Cases)
        {
            var outcome = await handler.Translate.TranslateAsync(
                evalUserId,
                new TranslateTextRequest(
                    item.SourceLanguage,
                    item.TargetLanguage,
                    item.Text,
                    item.LevelCode,
                    InstructionLocale: item.InstructionLocale,
                    RequestId: $"eval-{item.Id}", Operation: TranslationOperations.Explain),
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
