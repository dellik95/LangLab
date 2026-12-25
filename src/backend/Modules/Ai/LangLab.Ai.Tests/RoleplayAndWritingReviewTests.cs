using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Features.Roleplay.Sessions;
using LangLab.Ai.Application.Features.Roleplay.Summary;
using LangLab.Ai.Application.Features.Roleplay.Turns;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class RoleplayAndWritingReviewTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed record SessionActions(
        StartRoleplaySessionCommandHandler StartSession,
        GetRoleplaySessionQueryHandler GetSession);

    private sealed record WritingActions(
        CreateWritingReviewCommandHandler CreateReview,
        GetWritingReviewQueryHandler GetReview);

    private static async Task<(AiDbContext Db, SessionActions Sessions, RoleplayTurnHandler Turns, RoleplaySummaryHandler Summary, WritingActions Writing, MockLlmProvider Mock)> CreateHarnessAsync()
    {
        var db = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"ai_rw_{Guid.NewGuid():N}")
            .Options);

        await AiAgentSeeder.SeedAsync(db);

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));
        var options = new AiGatewayOptions
        {
            Provider = "Mock",
            Region = "swedencentral",
            EnforceEuResidency = true,
            DefaultMonthlySpendCapUsd = 5.00m
        };
        var mock = new MockLlmProvider();
        var aiRepo = new AiRepository(db);
        var tutorRepo = new AiTutorRepository(db);
        var roleplayRepo = new RoleplayRepository(db);
        var writingRepo = new WritingReviewRepository(db);

        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 },
            aiRepo,
            mock,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var sessions = new SessionActions(
            new StartRoleplaySessionCommandHandler(roleplayRepo, tutorRepo, clock),
            new GetRoleplaySessionQueryHandler(roleplayRepo, tutorRepo));
        var turns = new RoleplayTurnHandler(runner, roleplayRepo, tutorRepo, clock);
        var summary = new RoleplaySummaryHandler(runner, roleplayRepo, tutorRepo, clock);
        var writing = new WritingActions(
            new CreateWritingReviewCommandHandler(runner, writingRepo, clock),
            new GetWritingReviewQueryHandler(writingRepo));
        return (db, sessions, turns, summary, writing, mock);
    }

    [Fact]
    public async Task Roleplay_retries_the_same_client_message_after_a_real_provider_rate_limit()
    {
        var user = Guid.NewGuid();
        var (db, sessions, turns, _, _, mock) = await CreateHarnessAsync();
        var started = await sessions.StartSession.HandleAsync(user, new StartRoleplayRequest("restaurant-madrid", "uk"));
        var id = Assert.IsType<RoleplaySessionDetailDto>(started.Value).Id;
        var request = new SendRoleplayMessageRequest("Hola, la cuenta por favor.", "retry-me");
        await using var disposable = db;
        mock.FaultMode = MockLlmFaultMode.RateLimited;
        var limited = await turns.HandleAsync(user, id, request, "limited");
        Assert.IsType<TooManyRequestsFailure>(Assert.IsType<DomainFailure>(limited.Value).Value);
        db.ChangeTracker.Clear();
        mock.FaultMode = MockLlmFaultMode.None;
        var result = await turns.HandleAsync(user, id, request, "retried");
        Assert.IsType<SendRoleplayMessageResponse>(result.Value);
        var repeated = await turns.HandleAsync(user, id, request, "delivered");
        Assert.True(Assert.IsType<SendRoleplayMessageResponse>(repeated.Value).FromIdempotentCache);
        Assert.Equal(2, mock.CallCount);
        Assert.Equal(1, (await db.AiMessages.AsNoTracking().SingleAsync(m => m.ClientMessageId == "retry-me")).Attempt);
        Assert.Equal(2, await db.UsageReservations.CountAsync());
    }

    [Fact]
    public async Task Roleplay_RestaurantScenario_OrdersDishAsksBill_RestoresHistory_AndFinishIsIdempotent()
    {
        var (_, sessions, turns, summary, _, mock) = await CreateHarnessAsync();
        var studentId = Guid.CreateVersion7();
        var intruderId = Guid.CreateVersion7();

        // 1. Start restaurant scenario
        var startOutcome = await sessions.StartSession.HandleAsync(studentId, new StartRoleplayRequest("restaurant-madrid", "uk"));
        var started = Assert.IsType<RoleplaySessionDetailDto>(startOutcome.Value);
        Assert.Equal("restaurant-madrid", started.Scenario.Id);
        Assert.Equal("Active", started.Status);
        Assert.Single(started.Messages); // opening waiter line
        Assert.Equal(3, started.Missions.Count);
        Assert.All(started.Missions, m => Assert.False(m.Completed));

        var emptyTurn = await turns.HandleAsync(studentId, started.Id, new SendRoleplayMessageRequest("  ", "empty"), "trace-empty");
        Assert.IsType<ValidationFailure>(Assert.IsType<DomainFailure>(emptyTurn.Value).Value);

        // 2. Learner greets and orders paella
        var turn1Outcome = await turns.HandleAsync(
            studentId,
            started.Id,
            new SendRoleplayMessageRequest("¡Hola! Quisiera un agua y una paella, por favor.", "rp-msg-1"),
            "trace-rp-1");
        var turn1 = Assert.IsType<SendRoleplayMessageResponse>(turn1Outcome.Value);
        Assert.Contains(turn1.Session.Missions, m => m.Id == "greet" && m.Completed);
        Assert.Contains(turn1.Session.Missions, m => m.Id == "order" && m.Completed);

        // 3. Learner asks for the bill (la cuenta)
        var turn2Outcome = await turns.HandleAsync(
            studentId,
            started.Id,
            new SendRoleplayMessageRequest("Todo delicioso. ¿Me podría traer la cuenta, por favor?", "rp-msg-2"),
            "trace-rp-2");
        var turn2 = Assert.IsType<SendRoleplayMessageResponse>(turn2Outcome.Value);
        Assert.All(turn2.Session.Missions, m => Assert.True(m.Completed));

        // 4. Restore session returns full history & blocks other user
        var restoredOutcome = await sessions.GetSession.HandleAsync(studentId, started.Id);
        var restored = Assert.IsType<RoleplaySessionDetailDto>(restoredOutcome.Value);
        Assert.Equal(5, restored.Messages.Count); // opening + 2 user + 2 agent

        var intruderOutcome = await sessions.GetSession.HandleAsync(intruderId, started.Id);
        var forbidden = Assert.IsType<DomainFailure>(intruderOutcome.Value);
        Assert.Equal(AiErrorCodes.RoleplaySessionForbidden, forbidden.GetCode());

        // 5. Finish returns summary and repeated finish is idempotent (no second LLM call, single persisted summary)
        var finish1Outcome = await summary.HandleAsync(studentId, started.Id, "trace-fin-1");
        var finished1 = Assert.IsType<RoleplaySessionDetailDto>(finish1Outcome.Value);
        Assert.Equal("Completed", finished1.Status);
        Assert.NotNull(finished1.Summary);
        Assert.True(finished1.Summary!.GoalAchieved);
        Assert.NotEmpty(finished1.Summary.StrongPhrases);

        var callsAfterFirstFinish = mock.CallCount;
        var finish2Outcome = await summary.HandleAsync(studentId, started.Id, "trace-fin-2");
        var finished2 = Assert.IsType<RoleplaySessionDetailDto>(finish2Outcome.Value);
        Assert.Equal(callsAfterFirstFinish, mock.CallCount);
        Assert.Equal(finished1.Summary.OverallScore, finished2.Summary!.OverallScore);

        var last = new SendRoleplayMessageRequest("Todo delicioso. ¿Me podría traer la cuenta, por favor?", "rp-msg-2");
        var replay = await turns.HandleAsync(studentId, started.Id, last, "retry");
        var response = Assert.IsType<SendRoleplayMessageResponse>(replay.Value);
        Assert.True(response.FromIdempotentCache);
        Assert.Equal(turn2.AssistantMessage.Id, response.AssistantMessage.Id);
        Assert.Equal("Completed", response.Session.Status);
        var changed = await turns.HandleAsync(studentId, started.Id, new("Adiós", "rp-msg-2"), "changed");
        Assert.Equal(AiErrorCodes.RequestConflict, Assert.IsType<DomainFailure>(changed.Value).GetCode());
        var next = await turns.HandleAsync(studentId, started.Id, new("Adiós", "new"), "new");
        Assert.Equal(AiErrorCodes.RoleplayAlreadyFinished, Assert.IsType<DomainFailure>(next.Value).GetCode());
        Assert.Equal(callsAfterFirstFinish, mock.CallCount);
    }

    [Fact]
    public async Task WritingReview_AyerVoy_HighlightsExactVerbSpan_AndEnforcesOwnerIsolation()
    {
        var (_, _, _, _, writing, _) = await CreateHarnessAsync();
        var ownerId = Guid.CreateVersion7();
        var otherUserId = Guid.CreateVersion7();

        const string text = "Ayer voy al restaurante y tomo un cafe muy bueno.";
        var createOutcome = await writing.CreateReview.HandleAsync(
            ownerId,
            new CreateWritingReviewRequest(
                SourceText: text,
                TargetLanguage: "es",
                InstructionLocale: "uk",
                LevelCode: "A2",
                WritingType: "essay",
                SourceVersion: 1),
            "trace-wr-1");

        var review = Assert.IsType<WritingReviewDto>(createOutcome.Value);
        Assert.Equal(1, review.SourceVersion);

        // Must highlight exact UTF-16 span "voy" inside "Ayer voy" and explain past tense "fui" (#89)
        var voyAnn = Assert.Single(review.Annotations, a => a.OriginalText == "voy");
        Assert.Equal("grammar", voyAnn.Category);
        Assert.Equal("fui", voyAnn.Replacement);
        Assert.Equal("voy", text.Substring(voyAnn.Start, voyAnn.Length));

        // Spelling & style annotations are also categorized cleanly
        Assert.Contains(review.Annotations, a => a.Category == "spelling" && a.Replacement == "café");
        Assert.Contains(review.Annotations, a => a.Category == "style");

        // Owner can fetch directly; another user is blocked with 403 Forbidden
        var ownerFetch = await writing.GetReview.HandleAsync(ownerId, review.Id);
        Assert.IsType<WritingReviewDto>(ownerFetch.Value);

        var otherFetch = await writing.GetReview.HandleAsync(otherUserId, review.Id);
        var forbidden = Assert.IsType<DomainFailure>(otherFetch.Value);
        Assert.Equal(AiErrorCodes.WritingReviewForbidden, forbidden.GetCode());
    }

    [Fact]
    public void WritingReview_InvalidOrOutOfBoundsAnnotationSpan_IsDroppedNeverHighlightingWrongText()
    {
        const string source = "Ayer voy al parque.";
        var raw = new List<RawWritingAnnotation>
        {
            // Out-of-bounds offset with non-existent text -> must be dropped
            new(Start: 999, Length: 5, OriginalText: "inexistente", Category: "grammar", Replacement: "x", Explanation: "Invalid span"),
            // Negative start with no text -> must be dropped
            new(Start: -3, Length: 4, OriginalText: null, Category: "spelling", Replacement: "y", Explanation: "Negative start"),
            // Drifted start offset but valid OriginalText -> safely re-anchored to exact "voy"
            new(Start: 0, Length: 3, OriginalText: "voy", Category: "grammar", Replacement: "fui", Explanation: "Past tense")
        };

        var validated = AiWritingReviewRules.ValidateAndAnchorAnnotations(source, raw);

        var anchored = Assert.Single(validated);
        Assert.Equal(5, anchored.Start);
        Assert.Equal(3, anchored.Length);
        Assert.Equal("voy", source.Substring(anchored.Start, anchored.Length));
    }
}
