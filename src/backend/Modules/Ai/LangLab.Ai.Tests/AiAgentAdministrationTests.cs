using LangLab.Ai.Contracts;
using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Providers;
using LangLab.Ai.Infrastructure.Providers.AzureAi;
using LangLab.Ai.Infrastructure.Providers.Ollama;
using LangLab.Ai.Infrastructure.Providers.OpenAi;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AiAgentAdministrationTests
{
    private static AiDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"AgentAdministration_{Guid.NewGuid():N}")
            .Options;
        return new AiDbContext(options);
    }

    [Fact]
    public async Task Repeated_seed_preserves_disabled_and_archived_agents()
    {
        await using var db = CreateDb();
        var count = await AiAgentSeeder.SeedAsync(db);
        var tutor = await db.AgentVersions.SingleAsync(a => a.AgentKey == AiAgentKeys.Tutor);
        var translator = await db.AgentVersions.SingleAsync(a => a.AgentKey == AiAgentKeys.Translator);
        tutor.ToggleEnabled(false);
        translator.Archive();
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(0, await AiAgentSeeder.SeedAsync(db));
        Assert.Equal(count, await db.AgentVersions.CountAsync());
        Assert.False((await db.AgentVersions.FindAsync(tutor.Id))!.IsEnabled);
        Assert.False((await db.AgentVersions.FindAsync(translator.Id))!.IsActive);
    }

    [Fact]
    public void PromptTemplateRenderer_MergesCustomLanguageOverridesJson()
    {
        var renderer = new PromptTemplateRenderer();
        var outcome = renderer.Render(
            "Target: {targetLanguage} ({targetVariant}) {instructionLocale} {levelScale} {levelCode}\n{languageOverrides}",
            new PromptRenderParameters("es", "es-ES", "uk", "CEFR", "A1"),
            """{"es":"Always include vos/tú regional hints when relevant."}""");

        var rendered = Assert.IsType<RenderedPrompt>(outcome.Value);
        Assert.Equal("es-custom", rendered.LanguageOverrideKey);
        Assert.Contains("Always include vos/tú regional hints", rendered.SystemPrompt);
        Assert.Contains("ser vs estar", rendered.SystemPrompt);
    }

    [Fact]
    public async Task PublishVersion_RequiresPassingGoldenEval_ThenAllowsPublishAndRollback()
    {
        await using var db = CreateDb();
        await AiAgentSeeder.SeedAsync(db);

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));
        var repo = new AdminAiRepository(db);
        var renderer = new PromptTemplateRenderer();
        var createVersionCommand = new CreateVersionCommandHandler(repo, renderer, clock);
        var publishVersionCommand = new PublishVersionCommandHandler(repo, clock);
        var rollbackAgentCommand = new RollbackAgentCommandHandler(repo, clock);
        var playgroundHandler = new EvaluateVersionCommandHandler(repo, new MockLlmProvider(), renderer, clock);
        var adminId = Guid.NewGuid();

        var initialTranslator = await db.AgentVersions.SingleAsync(a => a.AgentKey == AiAgentKeys.Translator && a.IsActive);
        var initialVersion = initialTranslator.Version;

        // 1. Create next draft version for translator
        var createOutcome = await createVersionCommand.HandleAsync(
            AiAgentKeys.Translator,
            new CreateAgentVersionRequest(
                Provider: "AzureOpenAI",
                Model: "gpt-4.1-mini",
                PromptVersion: $"translator-v{initialVersion + 1}",
                SchemaVersion: "2.0",
                SystemPromptTemplate: AiAgentSeeder.DefaultTranslatorSystemPromptTemplate,
                EnabledToolsJson: """["lookup_language_grammar_rule"]""",
                LanguageOverridesJson: """{"es":"Emphasize verb tense nuances."}""",
                Temperature: 0.25f,
                MaxOutputTokens: 800,
                TimeoutSeconds: 30,
                InputPricePer1kTokensUsd: 0.00015m,
                OutputPricePer1kTokensUsd: 0.00060m,
                Notes: "Candidate prompt"),
            adminId);

        var draft = Assert.IsType<AdminAgentVersionDto>(createOutcome.Value);
        Assert.Equal(initialVersion + 1, draft.Version);
        Assert.Equal("Draft", draft.Status);
        Assert.Equal("NotRun", draft.EvalStatus);

        // 2. Publish BEFORE Golden Eval MUST fail with 409 Conflict (ai.eval_gate_required)
        var blockedPublish = await publishVersionCommand.HandleAsync(AiAgentKeys.Translator, draft.Id, adminId);
        var failure = Assert.IsType<DomainFailure>(blockedPublish.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.EvalGateRequired, conflict.Code);

        // 3. Run Golden Eval -> Passed
        var evalOutcome = await playgroundHandler.HandleAsync(
            AiAgentKeys.Translator,
            draft.Id,
            new EvaluateAgentVersionRequest("es", 0.90),
            adminId);
        var evalRun = Assert.IsType<AdminAgentEvalRunDto>(evalOutcome.Value);
        Assert.True(evalRun.Passed);
        Assert.True(evalRun.PassRate >= 0.90);
        Assert.Equal(evalRun.TotalCases, evalRun.Cases.Count);

        // 4. Publish AFTER Eval -> Succeeds, archives v2
        var publishOutcome = await publishVersionCommand.HandleAsync(AiAgentKeys.Translator, draft.Id, adminId);
        var published = Assert.IsType<AdminAgentVersionDto>(publishOutcome.Value);
        Assert.True(published.IsActive);
        Assert.Equal("Published", published.Status);

        // 5. Instant Rollback -> Restores previous version
        var rollbackOutcome = await rollbackAgentCommand.HandleAsync(AiAgentKeys.Translator, null, adminId);
        var rolledBack = Assert.IsType<AdminAgentVersionDto>(rollbackOutcome.Value);
        Assert.Equal(initialVersion, rolledBack.Version);
        Assert.True(rolledBack.IsActive);
        Assert.Equal("Published", rolledBack.Status);
    }

    [Fact]
    public async Task ToggleAgentDisabled_BlocksRuntimeAgentRunner()
    {
        await using var db = CreateDb();
        await AiAgentSeeder.SeedAsync(db);

        var clock = new FixedClock(DateTimeOffset.UtcNow);
        var adminHandler = new ToggleAgentCommandHandler(new AdminAiRepository(db));
        var toggleOutcome = await adminHandler.HandleAsync(AiAgentKeys.Translator, isEnabled: false);
        var summary = Assert.IsType<AdminAiAgentSummaryDto>(toggleOutcome.Value);
        Assert.False(summary.IsEnabled);

        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 },
            new AiRepository(db),
            new MockLlmProvider(),
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            new AiGatewayOptions { Region = "swedencentral", EnforceEuResidency = true },
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var runOutcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            new AgentRunRequest(
                Guid.NewGuid(),
                AiAgentKeys.Translator,
                "req-disabled-1",
                "trace-disabled-1",
                new PromptRenderParameters("es", "es-ES", "uk", "CEFR", "A1"),
                "Text",
                "Привіт, як справи?"),
            o => !string.IsNullOrWhiteSpace(o.Translation));

        var failure = Assert.IsType<DomainFailure>(runOutcome.Value);
        var conflict = Assert.IsType<ConflictFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.AgentDisabled, conflict.Code);
    }

    [Fact]
    public async Task PlaygroundAndAnalyticsAndSafetyReports_WorkEndToEndWithoutPii()
    {
        await using var db = CreateDb();
        await AiAgentSeeder.SeedAsync(db);

        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var clock = new FixedClock(now);
        var repo = new AdminAiRepository(db);
        var playground = new RunPlaygroundCommandHandler(repo, new MockLlmProvider(), new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(), new AiGatewayOptions { Provider = "Ollama", Ollama = new() { Model = "local-chat" } });
        var getUsageSummaryQuery = new GetUsageSummaryQueryHandler(repo, clock);
        var queryLogsQuery = new QueryLogsQueryHandler(repo, clock);
        var updateSafetyReportStatusCommand = new UpdateSafetyReportStatusCommandHandler(repo, clock);

        var pgOutcome = await playground.HandleAsync(
            new PlaygroundRunRequest(
                AgentKey: AiAgentKeys.Translator,
                VersionId: null,
                SystemPromptTemplate: null,
                LanguageOverridesJson: null,
                Model: "gpt-4.1-nano",
                Temperature: 0.2f,
                MaxOutputTokens: 500,
                TargetLanguage: "es",
                TargetVariant: "es-ES",
                InstructionLocale: "uk",
                LevelCode: "A1",
                SampleInput: "Привіт, як справи?"),
            Guid.NewGuid());

        var pgResult = Assert.IsType<PlaygroundRunResultDto>(pgOutcome.Value);
        Assert.Equal("local-chat", pgResult.Model);
        Assert.Equal(0m, pgResult.CostUsd);
        Assert.True(pgResult.InputModerationAllowed);
        Assert.True(pgResult.OutputModerationAllowed);
        Assert.Contains("Hola", pgResult.RawOutput);
        Assert.True(pgResult.InputTokens > 0);

        // Seed execution logs + safety report
        var studentId = Guid.NewGuid();
        db.AiExecutionLogs.AddRange(
            AiExecutionLog.Create(studentId, "r1", AiAgentKeys.Translator, null, "AzureOpenAI", "gpt-4.1-nano", "v2", "es", "uk", "A1", 200, 120, 0.0012m, 140, AiExecutionStatus.Succeeded, null, "trace-alpha-001", now.AddHours(-2)),
            AiExecutionLog.Create(studentId, "r2", AiAgentKeys.Tutor, null, "AzureOpenAI", "gpt-4.1-nano", "v1", "es", "uk", "A2", 300, 180, 0.0021m, 420, AiExecutionStatus.ProviderError, "ai.provider_unavailable", "trace-beta-002", now.AddHours(-1)));
        var report = AiSafetyReport.Create(studentId, AiAgentKeys.Tutor, "trace-beta-002", "Inaccurate grammar tip", "soy en Madrid", now.AddMinutes(-30));
        db.AiSafetyReports.Add(report);
        await db.SaveChangesAsync();

        var summary = await getUsageSummaryQuery.HandleAsync("30d", null, null);
        Assert.Equal(2, summary.TotalRequests);
        Assert.Equal(1, summary.ErrorRequests);
        Assert.Equal(420, summary.P95DurationMs);
        Assert.Equal(2, summary.ByAgent.Count);

        var logsPage = await queryLogsQuery.HandleAsync("30d", null, null, null, "trace-alpha", 1, 20);
        Assert.Equal(1, logsPage.TotalCount);
        Assert.StartsWith("usr_", logsPage.Items[0].AnonymizedUserHash);
        Assert.DoesNotContain(studentId.ToString(), logsPage.Items[0].AnonymizedUserHash);

        var updateOutcome = await updateSafetyReportStatusCommand.HandleAsync(
            report.Id,
            new UpdateAiSafetyReportStatusRequest("Resolved", "Adjusted Spanish ser/estar rule."),
            Guid.NewGuid());
        var updatedReport = Assert.IsType<AdminAiSafetyReportDto>(updateOutcome.Value);
        Assert.Equal("Resolved", updatedReport.Status);
        Assert.Equal("Adjusted Spanish ser/estar rule.", updatedReport.ResolutionNote);
    }

    [Fact]
    public async Task GetRuntimeConfig_ReturnsOnlyLiveDiscoveredProviderModels()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AiGatewayOptions
        {
            Provider = AiProviderNames.Ollama,
            EmbeddingProvider = AiGatewayOptions.Disabled,
            AllowRequestModelOverride = true,
            Timeout = 180,
            Ollama = new AiProviderOptions
            {
                Endpoint = "http://localhost:11434/v1",
                Model = "langlab-chat"
            },
            OpenAI = new AiProviderOptions
            {
                Endpoint = "https://api.openai.com/v1",
                Model = "gpt-4.1-mini",
                ApiKey = "sk-test-never-exposed"
            }
        });

        using var ollamaHttp = new HttpClient(new StubJsonHandler("""
            {"models":[{"name":"langlab-chat","size":4700000000,"details":{"parameter_size":"7B","quantization_level":"Q4_K_M"}},{"name":"custom-finetune:latest"}]}
            """));
        using var azureHttp = new HttpClient(new StubJsonHandler("{}"));
        using var openAiHttp = new HttpClient(new StubJsonHandler("""
            {"data":[{"id":"gpt-4.1-mini"},{"id":"whisper-1"}]}
            """));

        var resolver = new AiProviderStrategyResolver([
            new OllamaAiProviderStrategy(ollamaHttp),
            new AzureAiProviderStrategy(azureHttp),
            new OpenAiProviderStrategy(openAiHttp)
        ]);
        var catalog = new AiRuntimeCatalog(options, resolver);
        var handler = new GetRuntimeConfigQueryHandler(catalog);

        var runtime = await handler.HandleAsync();

        Assert.Equal(AiProviderNames.Ollama, runtime.ActiveProvider);
        Assert.Equal("langlab-chat", runtime.DefaultModel);
        Assert.True(runtime.AllowRequestModelOverride);
        Assert.True(runtime.IsLocalInference);
        Assert.Contains(runtime.Providers, p => p.Name == AiProviderNames.Ollama && p.IsActive && p.Reachable == true && p.CanManageModels);
        Assert.Contains(runtime.Providers, p => p.Name == AiProviderNames.OpenAI && p.IsConfigured && p.Reachable == true);
        Assert.DoesNotContain(runtime.Providers, p => p.Name == AiGatewayOptions.MockProvider);
        Assert.DoesNotContain(runtime.Models, m => m.Provider == AiGatewayOptions.MockProvider);
        Assert.Equal(3, runtime.Models.Count);
        Assert.Contains(runtime.Models, m =>
            m.Provider == AiProviderNames.Ollama
            && m.Model == "langlab-chat"
            && m.IsConfiguredDefault
            && m.IsInstalledLocally
            && m.SizeLabel == "4.4 GB"
            && m.Details == "7B · Q4_K_M"
            && !m.CanActivate
            && !m.CanDelete);
        Assert.Contains(runtime.Models, m =>
            m.Provider == AiProviderNames.Ollama
            && m.Model == "custom-finetune:latest"
            && m.IsInstalledLocally
            && m.CanActivate
            && m.CanDelete);
        Assert.Contains(runtime.Models, m =>
            m.Provider == AiProviderNames.OpenAI
            && m.Model == "gpt-4.1-mini"
            && !m.IsConfiguredDefault);
        Assert.DoesNotContain(runtime.Models, m => m.Model == "whisper-1");
        Assert.True(OllamaAiProviderStrategy.TryBuildApiUri("http://localhost:11434/v1", OllamaAiProviderStrategy.TagsApiPath, out var tagsUri));
        Assert.Equal("http://localhost:11434/api/tags", tagsUri.ToString());
    }

    [Fact]
    public async Task Playground_ReturnsGatewayTimeout_WhenProviderTimesOut()
    {
        await using var db = CreateDb();
        await AiAgentSeeder.SeedAsync(db);

        var repo = new AdminAiRepository(db);
        var failingProvider = new MockLlmProvider { FaultMode = MockLlmFaultMode.Timeout };
        var handler = new RunPlaygroundCommandHandler(
            repo,
            failingProvider,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            new AiGatewayOptions { Provider = "Ollama", Ollama = new() { Model = "qwen2.5:3b" } });

        var failedOutcome = await handler.HandleAsync(
            new PlaygroundRunRequest(
                AgentKey: AiAgentKeys.Translator,
                VersionId: null,
                SystemPromptTemplate: null,
                LanguageOverridesJson: null,
                Model: "qwen2.5:3b",
                Temperature: 0.2f,
                MaxOutputTokens: 300,
                TargetLanguage: "es",
                TargetVariant: "es-ES",
                InstructionLocale: "en",
                LevelCode: "A1",
                SampleInput: "Hello",
                Provider: "Ollama"),
            Guid.NewGuid());

        var failure = Assert.IsType<DomainFailure>(failedOutcome.Value);
        var unexpected = Assert.IsType<UnexpectedFailure>(failure.Value);
        Assert.Equal(UpstreamErrorKind.GatewayTimeout, unexpected.Kind);
    }

    private sealed class StubJsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
    }
}
