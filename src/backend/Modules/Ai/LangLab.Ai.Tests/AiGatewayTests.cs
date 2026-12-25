using LangLab.Ai.Contracts;
using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

internal sealed class FixedClock(DateTimeOffset utcNow) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = utcNow;
}

internal sealed class StubChatClient(string replyText) : IChatClient
{
    public string? LastInstructionsSeen { get; private set; }
    public int InvocationCount { get; private set; }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        InvocationCount++;
        LastInstructionsSeen = options?.Instructions
            ?? string.Join('\n', messages.Where(m => m.Role == ChatRole.System).Select(m => m.Text));

        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, replyText))
        {
            Usage = new UsageDetails { InputTokenCount = 42, OutputTokenCount = 18, TotalTokenCount = 60 }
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

public sealed class AiGatewayTests
{
    private static async Task<(AiDbContext Db, AgentRunner Runner, MockLlmProvider Provider, AiGatewayOptions Options)> CreateHarnessAsync(
        int monthlyTokenLimit = 10_000,
        decimal monthlySpendCapUsd = 5.00m,
        string region = "swedencentral",
        bool enforceEu = true,
        Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor? fault = null,
        TestEntitlements? access = null)
    {
        var dbName = $"AiTests_{Guid.NewGuid():N}";
        var dbOptions = new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase(dbName)
            .AddInterceptors(fault == null ? [] : new Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] { fault })
            .Options;

        var db = new AiDbContext(dbOptions);
        await AiAgentSeeder.SeedAsync(db);

        var options = new AiGatewayOptions
        {
            Provider = "Mock",
            Region = region,
            EnforceEuResidency = enforceEu,
            DefaultMonthlySpendCapUsd = monthlySpendCapUsd,
        };

        var provider = new MockLlmProvider();
        var repo = new AiRepository(db);
        var runner = new AgentRunner(new PlanTokenLimits { Pro = monthlyTokenLimit, Ultra = 300_000, Team = 500_000 },
            repo,
            provider,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            new FixedClock(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero)),
            NullLogger<AgentRunner>.Instance, access ?? new TestEntitlements());

        return (db, runner, provider, options);
    }

    [Fact]
    public async Task Plan_changes_apply_to_both_summary_and_reservations_without_resetting_usage()
    {
        var access = new TestEntitlements();
        var (db, runner, provider, options) = await CreateHarnessAsync(monthlyTokenLimit: 100_000, access: access);
        var user = Guid.NewGuid();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        var repo = new AiRepository(db);
        var summary = new GetAiQuotaQueryHandler(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 }, repo, options, clock, access);
        Assert.Equal(100_000, (await summary.HandleAsync(user)).RemainingTokens);
        Assert.Empty(await db.AiQuotas.ToArrayAsync());
        var active = await repo.TryReserveBudgetAsync(user, "reserved", "hash", AiAgentKeys.Translator,
            "2026-12", 100_000, 0.1m, 100_000, 5m, "trace", clock.UtcNow);
        Assert.Equal(BudgetReservationStatus.Reserved, active.Status);
        Assert.Equal(0, (await summary.HandleAsync(user)).RemainingTokens);

        access.Plan = "ultra";
        var run = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(user, "upgrade"), _ => true);
        Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(run.Value);
        var upgraded = await summary.HandleAsync(user);
        Assert.Equal(300_000, upgraded.MonthlyTokenLimit);
        Assert.Equal(100_000, upgraded.ReservedTokens);
        Assert.True(upgraded.UsedTokens > 0);

        access.Plan = "pro";
        await runner.RunStructuredAsync<AiTranslationAgentOutput>(BuildRequest(user, "downgrade"), _ => true);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(0, (await summary.HandleAsync(user)).RemainingTokens);
        access.Plan = "free";
        Assert.Equal(0, (await summary.HandleAsync(user)).MonthlyTokenLimit);
        await repo.ReleaseReservationAsync(active.Reservation!.Id, ReservationState.Released, clock.UtcNow);
        access.Plan = "team";
        var renewed = await summary.HandleAsync(user);
        Assert.Equal(500_000, renewed.MonthlyTokenLimit);
        Assert.Equal(upgraded.UsedTokens, renewed.UsedTokens);
        Assert.Equal(0, renewed.ReservedTokens);
    }

    [Fact]
    public void AgentDeadline_RecognizesWrappedTransportTimeoutAndPreservesCallerCancellation()
    {
        var timeout = AgentFailure.Map(new HttpRequestException("Transport closed"), "uk", cancelled: false, deadlineReached: true);
        Assert.Equal(AiErrorCodes.ProviderTimeout, timeout.Code);
        Assert.Equal(AiExecutionStatus.TimedOut, timeout.Status);

        var cancelled = AgentFailure.Map(new OperationCanceledException(), "en", cancelled: true, deadlineReached: true);
        Assert.Equal(AiErrorCodes.Cancelled, cancelled.Code);
        Assert.Equal(ReservationState.Released, cancelled.State);
    }

    [Fact]
    public async Task Lost_commit_acknowledgement_and_log_failure_do_not_charge_twice()
    {
        var faults = new LostAcknowledgement();
        var (db, runner, provider, _) = await CreateHarnessAsync(fault: faults);
        var request = BuildRequest(Guid.NewGuid(), "lost-ack");
        var first = await runner.RunStructuredAsync<AiTranslationAgentOutput>(request, _ => true);
        Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(first.Value);
        Assert.True(faults.Triggered);
        db.ChangeTracker.Clear();
        var replay = await runner.RunStructuredAsync<AiTranslationAgentOutput>(request, _ => true);
        Assert.True(Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(replay.Value).FromIdempotentCache);
        Assert.Equal(1, provider.CallCount);
        Assert.Empty(db.AiExecutionLogs);
        Assert.Equal(ReservationState.Committed, (await db.UsageReservations.SingleAsync()).State);
    }

    private sealed class LostAcknowledgement : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public bool Triggered { get; private set; }
        public override ValueTask<int> SavedChangesAsync(Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesCompletedEventData data,
            int result, CancellationToken cancellationToken = default)
        {
            if (!Triggered && data.Context!.ChangeTracker.Entries<UsageReservation>().Any(r => r.Entity.State == ReservationState.Committed))
            {
                Triggered = true;
                throw new IOException();
            }
            return ValueTask.FromResult(result);
        }

        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData data, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (data.Context!.ChangeTracker.Entries<AiExecutionLog>().Any()) throw new IOException();
            return ValueTask.FromResult(result);
        }
    }

    private static AgentRunRequest BuildRequest(Guid userId, string requestId, string text = "Привіт, як справи?", int estimatedTokens = 500) =>
        new(
            UserId: userId,
            AgentKey: AiAgentKeys.Translator,
            RequestId: requestId,
            CorrelationId: $"trace-{requestId}",
            PromptParameters: new PromptRenderParameters("es", "es-ES", "uk", "CEFR", "A1"),
            UserInputLabel: "Text to translate",
            UntrustedUserText: text,
            ExtraPromptMetadata: "Direction: uk -> es. Instruction locale for all explanations: uk.",
            EstimatedTokens: estimatedTokens);

    [Fact]
    public async Task Local_inference_uses_effective_model_and_tokens_without_charging_the_agent_template_price()
    {
        var (db, runner, _, options) = await CreateHarnessAsync();
        options.Provider = "Ollama";
        options.Ollama.Model = "local-chat";
        options.Ollama.Region = options.Region;
        var request = BuildRequest(Guid.NewGuid(), "local-run");
        var outcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(request, _ => true);
        var result = Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(outcome.Value);
        Assert.Equal("local-chat", result.Model);
        var log = await db.AiExecutionLogs.SingleAsync();
        Assert.Equal(result.Model, log.Model);
        Assert.Equal(0m, log.CostUsd);
        var quota = await db.AiQuotas.SingleAsync();
        Assert.True(quota.UsedTokens > 0);
        Assert.Equal(0m, quota.SpentUsd);
        Assert.NotEqual(result.Model, (await db.AgentVersions.SingleAsync(a => a.IsActive && a.AgentKey == request.AgentKey)).Model);
        await db.DisposeAsync();
    }

    [Fact]
    public async Task RunStructuredAsync_Succeeds_LogsUsageWithoutRawText_AndCommitsQuota()
    {
        var (db, runner, provider, _) = await CreateHarnessAsync();
        var userId = Guid.NewGuid();

        var outcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "req-ok-1"),
            o => !string.IsNullOrWhiteSpace(o.Translation) && !string.IsNullOrWhiteSpace(o.Explanation));

        var result = Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(outcome.Value);
        Assert.Contains("Hola", result.Output.Translation);
        Assert.False(result.FromIdempotentCache);
        Assert.Equal(1, provider.CallCount);

        var log = await db.AiExecutionLogs.SingleAsync();
        Assert.Equal(AiExecutionStatus.Succeeded, log.Status);
        Assert.Equal("Mock", log.Model);
        Assert.True(log.InputTokens > 0 && log.OutputTokens > 0);
        Assert.Equal("trace-req-ok-1", log.TraceId);

        var quota = await db.AiQuotas.SingleAsync(q => q.UserId == userId);
        Assert.Equal(0, quota.ReservedTokens);
        Assert.Equal(result.InputTokens + result.OutputTokens, quota.UsedTokens);
    }

    [Fact]
    public async Task RunStructuredAsync_RejectsInvalidSchema_AndReleasesReservation()
    {
        var (db, runner, provider, _) = await CreateHarnessAsync();
        provider.FaultMode = MockLlmFaultMode.InvalidJsonSchema;
        var userId = Guid.NewGuid();

        var outcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "req-bad-schema"),
            o => !string.IsNullOrWhiteSpace(o.Translation) && !string.IsNullOrWhiteSpace(o.Explanation));

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var unexpected = Assert.IsType<UnexpectedFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.SchemaValidationFailed, unexpected.Code);

        var quota = await db.AiQuotas.SingleAsync(q => q.UserId == userId);
        Assert.Equal(0, quota.ReservedTokens);
        Assert.Equal(0, quota.UsedTokens);

        var reservation = await db.UsageReservations.SingleAsync();
        Assert.Equal(ReservationState.Failed, reservation.State);
    }

    [Fact]
    public async Task RunStructuredAsync_HandlesTimeout_WithoutBlindRetry_AndReleasesQuota()
    {
        var (db, runner, provider, _) = await CreateHarnessAsync();
        provider.FaultMode = MockLlmFaultMode.Timeout;
        var userId = Guid.NewGuid();

        var outcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "req-timeout"),
            o => !string.IsNullOrWhiteSpace(o.Translation));

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var unexpected = Assert.IsType<UnexpectedFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.ProviderTimeout, unexpected.Code);
        Assert.Equal(1, provider.CallCount); // No blind retry on ambiguous timeout!

        var quota = await db.AiQuotas.SingleAsync(q => q.UserId == userId);
        Assert.Equal(0, quota.ReservedTokens);
    }

    [Fact]
    public async Task RunStructuredAsync_TwoParallelRequestsOnLastQuotaSlice_OnlyOneSucceeds()
    {
        var dbName = $"AiParallel_{Guid.NewGuid():N}";
        var dbOptions = new DbContextOptionsBuilder<AiDbContext>().UseInMemoryDatabase(dbName).Options;
        await using (var seedDb = new AiDbContext(dbOptions))
        {
            await AiAgentSeeder.SeedAsync(seedDb);
        }

        var options = new AiGatewayOptions
        {
            Provider = "Mock",
            Region = "swedencentral",
            EnforceEuResidency = true,
            DefaultMonthlySpendCapUsd = 5.00m,
        };

        var provider = new MockLlmProvider { SimulatedDelay = TimeSpan.FromMilliseconds(80) };
        var userId = Guid.NewGuid();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

        async Task<Outcome<AgentRunResult<AiTranslationAgentOutput>>> InvokeAsync(string reqId)
        {
            await using var db = new AiDbContext(dbOptions);
            var runner = new AgentRunner(new PlanTokenLimits { Pro = 600, Ultra = 300_000, Team = 500_000 },
                new AiRepository(db),
                provider,
                new RuleBasedAiContentModerator(),
                new PromptTemplateRenderer(),
                options,
                clock,
                NullLogger<AgentRunner>.Instance, new TestEntitlements());

            return await runner.RunStructuredAsync<AiTranslationAgentOutput>(
                BuildRequest(userId, reqId, estimatedTokens: 500),
                o => !string.IsNullOrWhiteSpace(o.Translation));
        }

        var results = await Task.WhenAll(InvokeAsync("parallel-1"), InvokeAsync("parallel-2"));

        var succeeded = results.Count(r => r.Value is AgentRunResult<AiTranslationAgentOutput>);
        var rateLimited = results.Count(r => r.Value is DomainFailure { Value: TooManyRequestsFailure });

        Assert.Equal(1, succeeded);
        Assert.Equal(1, rateLimited);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task RunStructuredAsync_ReplayedRequestId_ReturnsCachedResultWithoutSecondCharge()
    {
        var (db, runner, provider, _) = await CreateHarnessAsync();
        var userId = Guid.NewGuid();

        var first = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "idem-key-1"),
            o => !string.IsNullOrWhiteSpace(o.Translation));
        var second = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "idem-key-1"),
            o => !string.IsNullOrWhiteSpace(o.Translation));

        var firstRes = Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(first.Value);
        var secondRes = Assert.IsType<AgentRunResult<AiTranslationAgentOutput>>(second.Value);

        Assert.False(firstRes.FromIdempotentCache);
        Assert.True(secondRes.FromIdempotentCache);
        Assert.Equal(firstRes.Output.Translation, secondRes.Output.Translation);
        Assert.Equal(1, provider.CallCount); // Provider invoked ONLY once!
        Assert.Equal(1, await db.AiExecutionLogs.CountAsync());
    }

    [Fact]
    public async Task Replay_with_changed_input_cannot_read_the_original_response()
    {
        var (_, runner, provider, _) = await CreateHarnessAsync();
        var user = Guid.NewGuid();
        await runner.RunStructuredAsync<AiTranslationAgentOutput>(BuildRequest(user, "same"), _ => true);
        var other = await runner.RunStructuredAsync<AiTranslationAgentOutput>(BuildRequest(user, "same", "Інший текст"), _ => true);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(other.Value).Value);
        Assert.Equal(1, provider.CallCount);
    }

    [Fact]
    public async Task An_abandoned_reservation_releases_its_original_month_and_does_not_reopen_the_key()
    {
        var (db, _, _, _) = await CreateHarnessAsync();
        var repo = new AiRepository(db);
        var user = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 31, 23, 55, 0, TimeSpan.Zero);
        Task<BudgetReservationResult> Reserve(string key, DateTimeOffset time) =>
            repo.TryReserveBudgetAsync(user, key, key, "test", time.ToString("yyyy-MM"), 10, 0.6m,
                100, 1m, "trace", time);
        var first = await Reserve("a", now);
        Assert.Equal(BudgetReservationStatus.SpendCapExceeded, (await Reserve("b", now)).Status);
        Assert.Equal(BudgetReservationStatus.Reserved, (await Reserve("b", now.AddHours(2))).Status);
        Assert.Equal(BudgetReservationStatus.TerminalFailure, (await Reserve("a", now.AddHours(2))).Status);
        Assert.False(await repo.CommitReservationAsync(first.Reservation!.Id, 20, 1m, "{}", now.AddHours(2)));
        Assert.Equal(0m, (await db.AiQuotas.SingleAsync(q => q.PeriodKey == "2026-12")).ReservedUsd);
        Assert.Equal(0.6m, (await db.AiQuotas.SingleAsync(q => q.PeriodKey == "2027-01")).ReservedUsd);
    }

    [Fact]
    public async Task RunStructuredAsync_EnforcesMonthlySpendCap()
    {
        var (_, runner, provider, _) = await CreateHarnessAsync(monthlyTokenLimit: 1_000_000, monthlySpendCapUsd: 0.00001m);
        var userId = Guid.NewGuid();

        var outcome = await runner.RunStructuredAsync<AiTranslationAgentOutput>(
            BuildRequest(userId, "spend-cap-1", estimatedTokens: 500),
            o => !string.IsNullOrWhiteSpace(o.Translation));

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        var tooMany = Assert.IsType<TooManyRequestsFailure>(failure.Value);
        Assert.Equal(AiErrorCodes.MonthlySpendCapExceeded, tooMany.Code);
        Assert.Equal(0, provider.CallCount);
    }

    [Fact]
    public async Task AgentFrameworkPipeline_InjectsAIContextProviderToolsAndReturnsTypedOutput()
    {
        var stubClient = new StubChatClient("""{"translation":"Hola","explanation":"Greeting","usageNote":"Informal"}""");
        var toolRegistry = new LangLabAiToolRegistry();
        var configuredTools = toolRegistry.ResolveTools(["lookup_language_grammar_rule", "get_cefr_guidelines"]);
        Assert.Equal(2, configuredTools.Count);

        var contextProvider = new LangLabAgentContextProvider("CUSTOM_PEDAGOGICAL_CONTEXT_ES_A1", configuredTools);
        var baseAgent = new ChatClientAgent(
            stubClient,
            new ChatClientAgentOptions
            {
                Name = "langlab-translator-test",
                AIContextProviders = [contextProvider]
            });

        var quotaChecked = false;
        var mwContext = new LangLabAgentMiddlewareContext(
            "translator",
            "gpt-4.1-nano",
            "trace-af-1",
            "uk",
            QuotaPreCheck: _ =>
            {
                quotaChecked = true;
                return Task.FromResult(true);
            });

        var pipeline = new AIAgentBuilder(baseAgent)
            .Use(inner => new LangLabTelemetryAgentMiddleware(inner, mwContext, NullLogger.Instance))
            .Use(inner => new LangLabQuotaAgentMiddleware(inner, mwContext))
            .Use(inner => new LangLabSafetyAgentMiddleware(inner, new RuleBasedAiContentModerator(), mwContext))
            .Build();

        var typedResponse = await pipeline.RunAsync<AiTranslationAgentOutput>(
            "Привіт",
            serializerOptions: new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        Assert.True(quotaChecked);
        Assert.Equal(1, stubClient.InvocationCount);
        Assert.Contains("CUSTOM_PEDAGOGICAL_CONTEXT_ES_A1", stubClient.LastInstructionsSeen);
        Assert.NotNull(typedResponse.Result);
        Assert.Equal("Hola", typedResponse.Result.Translation);
        Assert.Equal("Greeting", typedResponse.Result.Explanation);
    }
}
