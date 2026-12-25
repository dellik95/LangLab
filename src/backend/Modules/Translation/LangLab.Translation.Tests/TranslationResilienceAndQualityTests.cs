using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using LangLab.Ai.Contracts;
using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Translation;
using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Translation.Tests;

public sealed class TranslationResilienceAndQualityTests
{
    private sealed class FakeClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;
    }

    private sealed class AdvancingDelay(FakeClock clock) : ITranslationDelay
    {
        public List<TimeSpan> Delays { get; } = [];
        public Task DelayAsync(TimeSpan delay, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Delays.Add(delay);
            clock.UtcNow += delay;
            return Task.CompletedTask;
        }
    }

    private sealed class QueueHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return respond(request, cancellationToken);
        }
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static async Task<TranslationDbContext> CreateDbAsync()
    {
        var db = new TranslationDbContext(new DbContextOptionsBuilder<TranslationDbContext>()
            .UseInMemoryDatabase($"TrResilience_{Guid.NewGuid():N}").Options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    [Fact]
    public void Failure_classifier_covers_all_HTTP_categories_and_RetryAfter_headers()
    {
        Assert.Equal(TranslationFailureKind.TerminalClientError, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.BadRequest));
        Assert.Equal(TranslationFailureKind.AuthOrRegion, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.Unauthorized));
        Assert.Equal(TranslationFailureKind.AuthOrRegion, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.Forbidden));
        Assert.Equal(TranslationFailureKind.TimeoutAfterSend, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.RequestTimeout));
        Assert.Equal(TranslationFailureKind.RateLimited, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.TooManyRequests));
        Assert.Equal(TranslationFailureKind.Transient, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.ServiceUnavailable));
        Assert.Equal(TranslationFailureKind.Transient, TranslationFailureClassifier.ClassifyHttpStatus(HttpStatusCode.BadGateway));

        var now = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
        using var deltaResp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        deltaResp.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
        Assert.Equal(TimeSpan.FromSeconds(3), TranslationFailureClassifier.ReadRetryAfter(deltaResp.Headers, now));

        using var dateResp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        dateResp.Headers.RetryAfter = new RetryConditionHeaderValue(now.AddSeconds(7));
        Assert.Equal(TimeSpan.FromSeconds(7), TranslationFailureClassifier.ReadRetryAfter(dateResp.Headers, now));

        var first = TranslationFailureClassifier.ComputeBackoff(0, 0.5);
        var capped = TranslationFailureClassifier.ComputeBackoff(10, 1.0);
        Assert.Equal(TimeSpan.FromMilliseconds(200), first);
        Assert.Equal(TimeSpan.FromSeconds(2), capped);
    }

    [Fact]
    public async Task Cloud_provider_handles_400_401_429_5xx_timeout_cancel_and_partial_output()
    {
        await using var db = await CreateDbAsync();
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
        var delay = new AdvancingDelay(clock);
        var opts = Options.Create(new TranslationOptions
        {
            InteractiveNmtBudgetSeconds = 10,
            InteractiveNmtAttemptTimeoutSeconds = 4,
            MaxNmtAttemptsPerProvider = 2,
            Azure = new AzureTranslationOptions { Key = "test-key", Region = "westeurope" }
        });
        var admission = new TranslationAdmission(db, clock, new StubEntitlements(), new LangLab.Billing.Contracts.TranslationLimits { Free = 5_000, Pro = 50_000, Ultra = 150_000, Team = 250_000 }, opts);
        var settings = await db.Set<TranslationProviderSettings>().SingleAsync(p => p.Name == TranslationProviderNames.Azure);
        settings.RetryCount = 1;
        settings.PricePerMillion = 10m;
        settings.CircuitFailures = 20;
        await db.SaveChangesAsync();

        var userId = Guid.NewGuid();
        PreparedTranslation Make(string text) => new(new TranslateTextRequest("en", "es", text, "A1", "", "en", "req-1"), "es-ES", "CEFR");

        // 1. 400 Bad Request -> Rejected, 0 cost, no retry, ValidationFailure
        var h400 = new QueueHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)));
        var p400 = new AzureTranslationProvider(new SingleClientFactory(h400), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        var r400 = await p400.GenerateBatchAsync(userId, [Make("bad")], "t1", settings, CancellationToken.None);
        Assert.Equal(1, h400.Calls);
        Assert.IsType<ValidationFailure>(((DomainFailure)r400[0].Value!).Value);

        // 2. 401 Unauthorized -> Rejected, 0 cost, no retry, fallback-eligible UnexpectedFailure
        var h401 = new QueueHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var p401 = new AzureTranslationProvider(new SingleClientFactory(h401), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        var r401 = await p401.GenerateBatchAsync(userId, [Make("auth")], "t2", settings, CancellationToken.None);
        Assert.Equal(1, h401.Calls);
        Assert.IsType<UnexpectedFailure>(((DomainFailure)r401[0].Value!).Value);

        // 3. 429 with Retry-After within budget -> waits and succeeds on retry
        var calls429 = 0;
        var h429 = new QueueHandler((_, _) =>
        {
            calls429++;
            if (calls429 == 1)
            {
                var resp = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                resp.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(1));
                return Task.FromResult(resp);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[] { new { translations = new[] { new { text = "Hola" } } } })
            });
        });
        var p429 = new AzureTranslationProvider(new SingleClientFactory(h429), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        var r429 = await p429.GenerateBatchAsync(userId, [Make("hello")], "t3", settings, CancellationToken.None);
        Assert.Equal(2, h429.Calls);
        Assert.Equal("Hola", Assert.IsType<TranslationProviderResult>(r429[0].Value!).Output.Translation);
        Assert.Contains(TimeSpan.FromSeconds(1), delay.Delays);

        // 4. 503 then 200 with partial output (1 valid, 1 empty)
        var calls503 = 0;
        var h503 = new QueueHandler((_, _) =>
        {
            calls503++;
            if (calls503 == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[]
                {
                    new { translations = new[] { new { text = "Buenos días" } } },
                    new { translations = new[] { new { text = "" } } }
                })
            });
        });
        var p503 = new AzureTranslationProvider(new SingleClientFactory(h503), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        var r503 = await p503.GenerateBatchAsync(userId, [Make("good morning"), Make("empty")], "t4", settings, CancellationToken.None);
        Assert.Equal(2, h503.Calls);
        Assert.Equal("Buenos días", Assert.IsType<TranslationProviderResult>(r503[0].Value!).Output.Translation);
        Assert.Equal(TranslationErrorCodes.SchemaValidationFailed, ((DomainFailure)r503[1].Value!).GetCode());

        // 5. Timeout after dispatch -> marks Unknown with conservative snapshot cost, no blind retry
        var hTimeout = new QueueHandler((_, _) => throw new TaskCanceledException("Simulated provider timeout"));
        var pTimeout = new AzureTranslationProvider(new SingleClientFactory(hTimeout), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        var rTimeout = await pTimeout.GenerateBatchAsync(userId, [Make("timed out text")], "t5", settings, CancellationToken.None);
        Assert.Equal(1, hTimeout.Calls);
        Assert.Equal(TranslationErrorCodes.ProviderTimeout, ((DomainFailure)rTimeout[0].Value!).GetCode());
        var unknownAttempt = await db.Set<TranslationAttempt>().Where(a => a.Status == TranslationAttemptStatus.Unknown).SingleAsync();
        Assert.True(unknownAttempt.CostUsd > 0m);

        // 6. Client cancellation -> marks Cancelled and propagates OperationCanceledException
        using var cts = new CancellationTokenSource();
        var hCancel = new QueueHandler((_, _) => { cts.Cancel(); throw new OperationCanceledException(cts.Token); });
        var pCancel = new AzureTranslationProvider(new SingleClientFactory(hCancel), db, admission, opts, clock, delay, NullLogger<AzureTranslationProvider>.Instance);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pCancel.GenerateBatchAsync(userId, [Make("cancel me")], "t6", settings, cts.Token));
        Assert.Contains(await db.Set<TranslationAttempt>().Select(a => a.Status).ToListAsync(), s => s == TranslationAttemptStatus.Cancelled);
    }

    [Fact]
    public async Task Attempt_recovery_releases_pre_send_reservations_and_finalizes_dispatched_crashes_as_unknown()
    {
        await using var db = await CreateDbAsync();
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
        var opts = Options.Create(new TranslationOptions { AttemptRecoveryCutoffSeconds = 60 });
        var userId = Guid.NewGuid();

        var preSendCrash = new TranslationAttempt
        {
            UserId = userId,
            Provider = TranslationProviderNames.Google,
            Operation = TranslationOperations.Plain,
            StartedAtUtc = clock.UtcNow.AddMinutes(-5),
            Characters = 1000,
            UnitType = TranslationUnitTypes.CodePoints,
            PricePerMillionSnapshot = 20m,
            Status = TranslationAttemptStatus.Reserved
        };
        var postSendCrash = new TranslationAttempt
        {
            UserId = userId,
            Provider = TranslationProviderNames.Google,
            Operation = TranslationOperations.Plain,
            StartedAtUtc = clock.UtcNow.AddMinutes(-5),
            Characters = 2000,
            UnitType = TranslationUnitTypes.CodePoints,
            PricePerMillionSnapshot = 20m,
            Status = TranslationAttemptStatus.Reserved
        };
        postSendCrash.MarkDispatched(clock.UtcNow.AddMinutes(-5));

        var liveAttempt = new TranslationAttempt
        {
            UserId = userId,
            Provider = TranslationProviderNames.Google,
            Operation = TranslationOperations.Plain,
            StartedAtUtc = clock.UtcNow.AddSeconds(-10),
            Characters = 500,
            PricePerMillionSnapshot = 20m,
            Status = TranslationAttemptStatus.Reserved
        };

        db.AddRange(preSendCrash, postSendCrash, liveAttempt);
        await db.SaveChangesAsync();

        var recovery = new TranslationAttemptRecovery(db, clock, opts, NullLogger<TranslationAttemptRecovery>.Instance);
        Assert.Equal(2, await recovery.RunOnceAsync(CancellationToken.None));

        var reloadedPre = await db.Set<TranslationAttempt>().SingleAsync(a => a.Id == preSendCrash.Id);
        var reloadedPost = await db.Set<TranslationAttempt>().SingleAsync(a => a.Id == postSendCrash.Id);
        var reloadedLive = await db.Set<TranslationAttempt>().SingleAsync(a => a.Id == liveAttempt.Id);

        Assert.Equal(TranslationAttemptStatus.Rejected, reloadedPre.Status);
        Assert.Equal(0m, reloadedPre.CostUsd);
        Assert.Equal(TranslationAttemptStatus.Unknown, reloadedPost.Status);
        Assert.Equal(0.04m, reloadedPost.CostUsd);
        Assert.Equal(TranslationAttemptStatus.Reserved, reloadedLive.Status);
    }

    [Fact]
    public void Batch_chunker_splits_by_provider_unit_limits_and_counts_non_BMP_emoji_accurately()
    {
        var emojiText = string.Concat(Enumerable.Repeat("😀", 100)); // 200 UTF-16 chars, 100 Unicode code points
        Assert.Equal(200, emojiText.Length);
        Assert.Equal(100, emojiText.EnumerateRunes().Count());

        var provider = new StubUnitProvider(maxItems: 5, maxUnits: 250, countRunes: true);
        var works = Enumerable.Range(0, 5).Select(i =>
        {
            var req = new TranslateTextRequest("en", "es", emojiText, "A1", "", "en", $"req-{i}");
            var key = TranslationIdentity.Create("k", i.ToString());
            return new TranslationWork(new PreparedTranslation(req, "es-ES", "CEFR"), key, null, key, key, false);
        }).ToArray();

        var chunks = TranslationBatchChunker.Chunk(works, provider);
        // 250 code-point cap fits 2 items (200 code points) per chunk -> [2, 2, 1]
        Assert.Equal([2, 2, 1], chunks.Select(c => c.Length).ToArray());
    }

    [Fact]
    public void Quality_validator_enforces_numbers_target_script_explanation_locale_and_uncertain_flags()
    {
        var numericReq = new TranslateTextRequest("es", "uk", "Tengo 25 euros hoy", "A1", "", "uk");
        Assert.Equal(TranslationQualityStatuses.Rejected, TranslationQualityValidator.Assess(numericReq, "Сьогодні в мене є євро", null).Status);
        Assert.Equal(TranslationQualityStatuses.Verified, TranslationQualityValidator.Assess(numericReq, "Сьогодні в мене є 25 євро", null).Status);

        var sentenceReq = new TranslateTextRequest("es", "uk", "¿Cómo estás hoy amigo mío?", "A1", "", "uk");
        Assert.Equal(TranslationQualityStatuses.Rejected,
            TranslationQualityValidator.Assess(sentenceReq, "How are you doing today my good friend?", null).Status);

        var explainReq = new TranslateTextRequest("es", "uk", "Hola", "A1", "", "uk", Operation: TranslationOperations.Explain);
        Assert.Equal(TranslationQualityStatuses.Rejected,
            TranslationQualityValidator.Assess(explainReq, "Привіт", "This is an informal Spanish greeting used everywhere.").Status);
        Assert.Equal(TranslationQualityStatuses.Verified,
            TranslationQualityValidator.Assess(explainReq, "Привіт", "Це неформальне іспанське привітання.").Status);

        var properNounReq = new TranslateTextRequest("es", "uk", "Madrid", "A1", "", "uk");
        Assert.Equal(TranslationQualityStatuses.Uncertain,
            TranslationQualityValidator.Assess(properNounReq, "Madrid", null).Status);

        var negationReq = new TranslateTextRequest("es", "uk", "No quiero ir ahora", "A1", "", "uk");
        Assert.Equal(TranslationQualityStatuses.Uncertain,
            TranslationQualityValidator.Assess(negationReq, "Я хочу піти зараз", null).Status);
    }

    [Fact]
    public void Route_selector_evaluates_ordered_candidates_circuits_fallback_and_guest_rules()
    {
        var configured = new List<TranslationProviderSettings>
        {
            new() { Name = TranslationProviderNames.Google, Priority = 1, Enabled = true, Languages = "es,uk,en" },
            new() { Name = TranslationProviderNames.Azure, Priority = 2, Enabled = true, AllowFallback = true, Languages = "es,uk,en" },
            new() { Name = TranslationProviderNames.Ai, Priority = 3, Enabled = true, Languages = "es,uk,en" }
        };
        var providers = new ITranslationProvider[]
        {
            new StubUnitProvider(10, 5000, true, TranslationProviderNames.Google, supportsPlain: true),
            new StubUnitProvider(10, 10000, false, TranslationProviderNames.Azure, supportsPlain: true),
            new StubUnitProvider(1, 4000, false, TranslationProviderNames.Ai, supportsPlain: false)
        };
        var plainReq = new TranslateTextRequest("es", "uk", "Hola", "A1", "", "uk");
        var openCircuits = new Dictionary<string, bool> { [TranslationProviderNames.Google] = true };

        var evaluated = TranslationRouteSelector.Evaluate(configured, providers, plainReq, openCircuits: openCircuits, isGuest: true);
        Assert.Equal("circuit_open", evaluated[0].Reason);
        Assert.True(evaluated[1].Eligible);
        Assert.Equal(TranslationProviderNames.Azure, evaluated[1].Provider);
        Assert.Equal("guest_disallowed", evaluated[2].Reason);
    }

    [Fact]
    public async Task Ticket_wait_timeout_returns_504_and_explain_degrades_gracefully_to_cached_plain_translation()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
        var delay = new AdvancingDelay(clock);
        var execOptions = new ShortTicketWaitOptions();
        var userId = Guid.NewGuid();
        var request = new TranslateTextRequest("en", "es", "Good morning", "A1", "", "en", "req-wait", Operation: TranslationOperations.Plain);

        // 1. Ticket wait expires cleanly with ProviderTimeout (maps to HTTP 504) instead of infinite polling
        var contendedStore = new ContendedTicketStore();
        var policy = new TranslationPolicy(new SingleSpanishRegistry(), new StubEntitlements(), new StubAiTranslatorAgent(), new StubSessionAccessor());
        var generation = new TranslationGeneration([], contendedStore, clock, policy, execOptions);
        var handler = new ResolveTranslationBatchCommandHandler(contendedStore, policy, generation, clock, delay, execOptions);
        var timeoutOutcome = (await handler.HandleAsync(userId, [request], "trace-wait", CancellationToken.None))[0];
        Assert.Equal(TranslationErrorCodes.ProviderTimeout, ((DomainFailure)timeoutOutcome.Value!).GetCode());
        Assert.NotEmpty(delay.Delays);

        // 2. When explain AI fails, an existing plain translation is returned as a degraded partial result
        var degradedStore = new DegradedPlainFallbackStore(userId, request);
        var failingGen = new TranslationGeneration([], degradedStore, clock, policy, execOptions);
        var degradedHandler = new ResolveTranslationBatchCommandHandler(degradedStore, policy, failingGen, clock, delay, execOptions);
        var explainReq = request with { RequestId = "req-explain", Operation = TranslationOperations.Explain };
        var explainOutcome = (await degradedHandler.HandleAsync(userId, [explainReq], "trace-degrade", CancellationToken.None))[0];
        var dto = Assert.IsType<TranslationResultDto>(explainOutcome.Value);
        Assert.Equal("Buenos días", dto.Translation);
        Assert.Equal(TranslationOperations.Explain, dto.Operation);
        Assert.Equal(string.Empty, dto.Explanation);
        Assert.NotNull(dto.ExplanationUnavailableReason);
        Assert.True(dto.FromIdempotentCache);
        Assert.False(dto.IsFallback);
    }

    private sealed class ShortTicketWaitOptions : ITranslationExecutionOptions
    {
        public int InteractiveNmtBudgetSeconds => 5;
        public int InteractiveNmtAttemptTimeoutSeconds => 2;
        public int MaxNmtAttemptsPerProvider => 2;
        public int AiBudgetSeconds => 10;
        public int TicketWaitMaxSeconds => 1;
        public int AttemptRecoveryCutoffSeconds => 60;
    }

    private sealed class SingleSpanishRegistry : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto Spanish = new(
            "es", "es-ES", "Español", new Dictionary<string, string> { ["en"] = "Spanish", ["uk"] = "Іспанська" },
            true, "CEFR", "ltr", "#F5A623", [], "es-ES-ElviraNeural", "es-ES", "es-default");
        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<LanguageProfileDto>>([Spanish]);
        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken ct = default) =>
            Task.FromResult(code == "es" ? Spanish : null);
    }

    private sealed class StubSessionAccessor : IUserSessionAccessor
    {
        public UserSessionContext Current => new(
            null, null, false, [], "en", "es", "A1", "UTC", "free", new Dictionary<string, bool>());
    }

    private sealed class ContendedTicketStore : ITranslationStore
    {
        public void Remember(Guid owner, string key, TranslationEntry entry) { }
        public Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct, string? standardKey = null) => Task.FromResult<TranslationEntry?>(null);
        public Task<GenerationTicket?> TryStartAsync(Guid owner, string key, CancellationToken ct) => Task.FromResult<GenerationTicket?>(null);
        public Task<bool> TryPublishAsync(GenerationTicket ticket, TranslationEntry entry, CancellationToken ct) => Task.FromResult(false);
        public Task AbandonAsync(GenerationTicket ticket) => Task.CompletedTask;
        public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) => Task.FromResult<List<TranslationProviderSettings>>([]);
    }

    private sealed class DegradedPlainFallbackStore : ITranslationStore
    {
        private readonly TranslationEntry plainEntry;
        private readonly string plainStandardKey;

        public DegradedPlainFallbackStore(Guid owner, TranslateTextRequest plainReq)
        {
            plainStandardKey = TranslationIdentity.Standard(plainReq.Text, plainReq.SourceLanguage, plainReq.TargetLanguage, plainReq.InstructionLocale!);
            plainEntry = TranslationEntry.Create(owner, "plain-1", plainReq.SourceLanguage, plainReq.TargetLanguage,
                plainReq.InstructionLocale!, plainReq.LevelCode!, plainReq.Text, "Buenos días", "{}", "trace-plain", DateTimeOffset.UtcNow);
            plainEntry.SetOrigin(plainStandardKey, "", TranslationProviderNames.Google, "standard", "", TranslationOperations.Plain);
        }

        public void Remember(Guid owner, string key, TranslationEntry entry) { }
        public Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct, string? standardKey = null) =>
            Task.FromResult(standardKey == plainStandardKey ? plainEntry : null);
        public Task<GenerationTicket?> TryStartAsync(Guid owner, string key, CancellationToken ct) =>
            Task.FromResult<GenerationTicket?>(new GenerationTicket(key, Guid.NewGuid()));
        public Task<bool> TryPublishAsync(GenerationTicket ticket, TranslationEntry entry, CancellationToken ct) => Task.FromResult(true);
        public Task AbandonAsync(GenerationTicket ticket) => Task.CompletedTask;
        public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) =>
            Task.FromResult(new List<TranslationProviderSettings>
            {
                new() { Name = TranslationProviderNames.Ai, Priority = 1, Enabled = true, Languages = "en,es,uk" }
            });
    }

    private sealed class StubEntitlements : IEntitlementChecker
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

    private sealed class StubAiTranslatorAgent : IAiTranslatorAgent
    {
        public bool IsConfigured => true;
        public Task<Outcome<string>> GetConfigFingerprintAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<Outcome<string>>("stub-fingerprint");
        public Task<Outcome<AiTranslationAgentResult>> TranslateAsync(AiTranslationAgentInput input, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubUnitProvider(int maxItems, int maxUnits, bool countRunes, string name = "Stub", bool supportsPlain = true) : ITranslationProvider
    {
        public string Name => name;
        public TranslationProviderLimits Limits => new(maxItems, maxUnits, countRunes ? TranslationUnitTypes.CodePoints : TranslationUnitTypes.Utf16Chars);
        public int CountUnits(string text) => countRunes ? text.EnumerateRunes().Count() : text.Length;
        public bool IsReady(TranslationProviderSettings settings) => true;
        public bool Supports(TranslateTextRequest input) => supportsPlain
            ? input.Operation == TranslationOperations.Plain
            : input.Operation != TranslationOperations.Plain;
        public Task<IReadOnlyList<Outcome<TranslationProviderResult>>> GenerateBatchAsync(
            Guid userId, IReadOnlyList<PreparedTranslation> inputs, string traceId, TranslationProviderSettings settings,
            CancellationToken ct, TranslationExecutionContext? context = null) =>
            throw new NotSupportedException();
    }
}
