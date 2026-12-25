using LangLab.Billing.Contracts;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class TutorAndExerciseGeneratorTests
{
    private sealed class StubPrivateSessionLauncher : IPrivatePracticeSessionLauncher
    {
        public int LaunchCount { get; private set; }
        public StartPrivatePracticeSessionCommand? LastCommand { get; private set; }

        public Task<Guid> StartPrivateSessionAsync(
            StartPrivatePracticeSessionCommand command,
            CancellationToken cancellationToken = default)
        {
            LaunchCount++;
            LastCommand = command;
            return Task.FromResult(Guid.NewGuid());
        }
    }

    private sealed record TutorActions(
        CreateConversationCommandHandler CreateConversation,
        SendMessageCommandHandler SendMessage,
        GetConversationQueryHandler GetConversation,
        DeleteConversationCommandHandler DeleteConversation);

    private sealed record ExerciseActions(
        GenerateExerciseSetCommandHandler GenerateSet,
        StartPrivateSessionCommandHandler StartPrivateSession,
        SubmitForEditorialReviewCommandHandler SubmitForEditorialReview);

    private static async Task<(
        AiDbContext Db,
        TutorActions Tutor,
        ExerciseActions Generator,
        MockLlmProvider Provider,
        StubPrivateSessionLauncher Launcher)> CreateHarnessAsync(IAiChatProvider? customProvider = null)
    {
        var dbOptions = new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"AiTutorGenTests_{Guid.NewGuid():N}")
            .Options;

        var db = new AiDbContext(dbOptions);
        await AiAgentSeeder.SeedAsync(db);

        var options = new AiGatewayOptions
        {
            Provider = "Mock",
            Region = "swedencentral",
            EnforceEuResidency = true,
            DefaultMonthlySpendCapUsd = 5.00m
        };

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero));
        var provider = new MockLlmProvider();
        var aiRepo = new AiRepository(db);
        var tutorRepo = new AiTutorRepository(db);
        var genRepo = new ExerciseGeneratorRepository(db);
        var launcher = new StubPrivateSessionLauncher();

        var runner = new AgentRunner(new PlanTokenLimits { Pro = 50_000, Ultra = 300_000, Team = 500_000 },
            aiRepo,
            customProvider ?? provider,
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var tutor = new TutorActions(
            new CreateConversationCommandHandler(tutorRepo, clock),
            new SendMessageCommandHandler(runner, tutorRepo, clock),
            new GetConversationQueryHandler(tutorRepo),
            new DeleteConversationCommandHandler(tutorRepo));
        var generator = new ExerciseActions(
            new GenerateExerciseSetCommandHandler(runner, genRepo, clock),
            new StartPrivateSessionCommandHandler(genRepo, launcher),
            new SubmitForEditorialReviewCommandHandler(genRepo));

        return (db, tutor, generator, provider, launcher);
    }

    private sealed class PausedProvider : IAiChatProvider
    {
        public MockLlmProvider Inner { get; } = new();
        public string ProviderName => Inner.ProviderName;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<AiProviderResponse<T>> CompleteStructuredAsync<T>(AiProviderRequest request,
            CancellationToken cancellationToken = default) where T : notnull
        {
            Started.SetResult();
            await Resume.Task.WaitAsync(cancellationToken);
            return await Inner.CompleteStructuredAsync<T>(request, cancellationToken);
        }
    }

    [Fact]
    public async Task Parallel_delivery_keeps_the_owners_turn_pending_and_charges_once()
    {
        var provider = new PausedProvider();
        var (db, tutor, _, _, _) = await CreateHarnessAsync(provider);
        await using var disposable = db;
        var user = Guid.NewGuid();
        var created = await tutor.CreateConversation.HandleAsync(user, new CreateAiConversationRequest("es", "uk", "B1", "grammar"));
        var id = Assert.IsType<AiConversationSummaryDto>(created.Value).Id;
        var request = new SendTutorMessageRequest("Hola, soy en Madrid hoy!", "parallel");
        var first = tutor.SendMessage.HandleAsync(user, id, request, "first");
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var duplicate = await tutor.SendMessage.HandleAsync(user, id, request, "duplicate");
            Assert.Equal(AiErrorCodes.RequestInProgress, Assert.IsType<DomainFailure>(duplicate.Value).GetCode());
            Assert.Equal(AiMessageState.Pending, (await db.AiMessages.AsNoTracking().SingleAsync()).State);
        }
        finally
        {
            provider.Resume.TrySetResult();
        }
        Assert.IsType<SendTutorMessageResponse>((await first).Value);
        Assert.Equal(1, provider.Inner.CallCount);
        Assert.Equal(ReservationState.Committed, (await db.UsageReservations.AsNoTracking().SingleAsync()).State);
    }

    [Fact]
    public async Task Tutor_retries_the_same_client_message_after_a_real_provider_rate_limit()
    {
        var user = Guid.NewGuid();
        var (db, tutor, _, mock, _) = await CreateHarnessAsync();
        var created = await tutor.CreateConversation.HandleAsync(user, new CreateAiConversationRequest("es", "uk", "B1", "grammar"));
        var id = Assert.IsType<AiConversationSummaryDto>(created.Value).Id;
        var request = new SendTutorMessageRequest("Hola, soy en Madrid hoy!", "retry-me");
        await using var disposable = db;
        mock.FaultMode = MockLlmFaultMode.RateLimited;
        var limited = await tutor.SendMessage.HandleAsync(user, id, request, "limited");
        Assert.IsType<TooManyRequestsFailure>(Assert.IsType<DomainFailure>(limited.Value).Value);
        db.ChangeTracker.Clear();
        mock.FaultMode = MockLlmFaultMode.None;
        var result = await tutor.SendMessage.HandleAsync(user, id, request, "retried");
        Assert.IsType<SendTutorMessageResponse>(result.Value);
        var repeated = await tutor.SendMessage.HandleAsync(user, id, request, "delivered");
        Assert.True(Assert.IsType<SendTutorMessageResponse>(repeated.Value).FromIdempotentCache);
        Assert.Equal(2, mock.CallCount);
        Assert.Equal(1, (await db.AiMessages.AsNoTracking().SingleAsync(m => m.ClientMessageId == "retry-me")).Attempt);
        Assert.Equal(2, await db.UsageReservations.CountAsync());
    }

    [Fact]
    public async Task Tutor_Conversation_PersistsMessageOrderAndLevelAcrossReload()
    {
        var (db, tutor, _, _, _) = await CreateHarnessAsync();
        await using var _ = db;
        var userId = Guid.NewGuid();

        var created = await tutor.CreateConversation.HandleAsync(
            userId,
            new CreateAiConversationRequest("es", "uk", "B1", "grammar"));
        var conv = Assert.IsType<AiConversationSummaryDto>(created.Value);

        var first = await tutor.SendMessage.HandleAsync(
            userId,
            conv.Id,
            new SendTutorMessageRequest("Hola, soy en Madrid hoy!", "msg-1"),
            "trace-1");
        var firstResp = Assert.IsType<SendTutorMessageResponse>(first.Value);
        Assert.Equal(1, firstResp.UserMessage.Sequence);
        Assert.Equal(2, firstResp.AssistantMessage.Sequence);
        Assert.NotEmpty(firstResp.AssistantMessage.Corrections);
        Assert.Equal("tutor-v1", firstResp.AssistantMessage.PromptVersion);

        var second = await tutor.SendMessage.HandleAsync(
            userId,
            conv.Id,
            new SendTutorMessageRequest("Gracias, ahora digo: estoy en Madrid.", "msg-2"),
            "trace-2");
        Assert.IsType<SendTutorMessageResponse>(second.Value);

        // Reload conversation and verify order, roles, level, and count
        var reloaded = await tutor.GetConversation.HandleAsync(userId, conv.Id);
        var detail = Assert.IsType<AiConversationDetailDto>(reloaded.Value);
        Assert.Equal("B1", detail.Conversation.LevelCode);
        Assert.Equal("es", detail.Conversation.TargetLanguage);
        Assert.Equal("uk", detail.Conversation.InstructionLocale);
        Assert.Equal(4, detail.Messages.Count);
        Assert.Equal([1, 2, 3, 4], detail.Messages.Select(m => m.Sequence).ToArray());
        Assert.Equal(["User", "Assistant", "User", "Assistant"], detail.Messages.Select(m => m.Role).ToArray());
    }

    [Fact]
    public async Task Tutor_SameClientMessageId_IsIdempotentAndDoesNotDuplicate()
    {
        var (db, tutor, _, provider, _) = await CreateHarnessAsync();
        await using var _ = db;
        var userId = Guid.NewGuid();

        var conv = Assert.IsType<AiConversationSummaryDto>(
            (await tutor.CreateConversation.HandleAsync(userId, new CreateAiConversationRequest("es", "uk", "A2", "practice"))).Value);

        var first = Assert.IsType<SendTutorMessageResponse>(
            (await tutor.SendMessage.HandleAsync(userId, conv.Id, new SendTutorMessageRequest("¡Hola!", "client-dup-1"), "t1")).Value);
        var second = Assert.IsType<SendTutorMessageResponse>(
            (await tutor.SendMessage.HandleAsync(userId, conv.Id, new SendTutorMessageRequest("¡Hola!", "client-dup-1"), "t2")).Value);

        Assert.False(first.FromIdempotentCache);
        Assert.True(second.FromIdempotentCache);
        Assert.Equal(first.UserMessage.Id, second.UserMessage.Id);
        Assert.Equal(first.AssistantMessage.Id, second.AssistantMessage.Id);
        Assert.Equal(1, provider.CallCount);
        Assert.Equal(2, await db.AiMessages.CountAsync(m => m.ConversationId == conv.Id));
    }

    [Fact]
    public async Task Tutor_ProviderFailure_SavesFailedUserMessageAndAllowsRetryWithoutDuplication()
    {
        var (db, tutor, _, provider, _) = await CreateHarnessAsync();
        await using var _ = db;
        var userId = Guid.NewGuid();

        var conv = Assert.IsType<AiConversationSummaryDto>(
            (await tutor.CreateConversation.HandleAsync(userId, new CreateAiConversationRequest("es", "en", "A2", "conversation"))).Value);

        // 1. Simulate timeout
        provider.FaultMode = MockLlmFaultMode.Timeout;
        var failedOutcome = await tutor.SendMessage.HandleAsync(
            userId,
            conv.Id,
            new SendTutorMessageRequest("¿Cómo estás hoy?", "retry-msg-1"),
            "trace-fail");
        Assert.IsType<DomainFailure>(failedOutcome.Value);

        var afterFail = Assert.IsType<AiConversationDetailDto>((await tutor.GetConversation.HandleAsync(userId, conv.Id)).Value);
        var failedMsg = Assert.Single(afterFail.Messages);
        Assert.Equal("Failed", failedMsg.State);
        Assert.Equal(AiErrorCodes.ProviderTimeout, failedMsg.ErrorCode);

        // 2. Recover provider and retry with SAME clientMessageId
        provider.FaultMode = MockLlmFaultMode.None;
        var retriedOutcome = await tutor.SendMessage.HandleAsync(
            userId,
            conv.Id,
            new SendTutorMessageRequest("¿Cómo estás hoy?", "retry-msg-1"),
            "trace-ok");
        var retried = Assert.IsType<SendTutorMessageResponse>(retriedOutcome.Value);

        Assert.Equal(failedMsg.Id, retried.UserMessage.Id);
        Assert.Equal("Completed", retried.UserMessage.State);
        Assert.Equal("Completed", retried.AssistantMessage.State);
        Assert.Equal(2, await db.AiMessages.CountAsync(m => m.ConversationId == conv.Id));
    }

    [Fact]
    public async Task Tutor_IsolationAndDeletion_EnforcesOwnership()
    {
        var (db, tutor, _, _, _) = await CreateHarnessAsync();
        await using var _ = db;
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var conv = Assert.IsType<AiConversationSummaryDto>(
            (await tutor.CreateConversation.HandleAsync(ownerId, new CreateAiConversationRequest("es", "uk", "A1", "practice"))).Value);

        var otherRead = await tutor.GetConversation.HandleAsync(otherUserId, conv.Id);
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(otherRead.Value).Value);

        var otherSend = await tutor.SendMessage.HandleAsync(otherUserId, conv.Id, new SendTutorMessageRequest("Hi", "m1"), "t1");
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(otherSend.Value).Value);

        var otherDelete = await tutor.DeleteConversation.HandleAsync(otherUserId, conv.Id);
        Assert.IsType<NotFoundFailure>(Assert.IsType<DomainFailure>(otherDelete.Value).Value);

        var ownerDelete = await tutor.DeleteConversation.HandleAsync(ownerId, conv.Id);
        Assert.IsType<Success>(ownerDelete.Value);
        Assert.Empty(await db.AiConversations.ToListAsync());
    }

    [Fact]
    public async Task ExerciseGenerator_FiveRequestedExercises_ProducesValidatedSetWithoutAnswerKeysInStudentPayload()
    {
        var (db, _, generator, _, _) = await CreateHarnessAsync();
        await using var _ = db;
        var userId = Guid.NewGuid();

        var outcome = await generator.GenerateSet.HandleAsync(
            userId,
            new GenerateExerciseSetRequest("Ser vs Estar", "es", "uk", "A2", "Mixed", Count: 5, RequestId: "gen-1"),
            "trace-gen-1");

        var detail = Assert.IsType<ExerciseSetDetailDto>(outcome.Value);
        Assert.Equal("Completed", detail.Job.Status);
        Assert.Equal(5, detail.Job.RequestedCount);
        Assert.Equal(5, detail.Exercises.Count);
        Assert.All(detail.Exercises, ex => Assert.StartsWith("ai:exercise-generator:", ex.AiAuthorAttribution));

        // Verify student-facing serialized JSON NEVER exposes answer keys!
        var serializedStudentPayload = JsonSerializer.Serialize(detail);
        Assert.DoesNotContain("correctIndex", serializedStudentPayload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("acceptedAnswers", serializedStudentPayload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("orderedTokens", serializedStudentPayload, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AnswerKeyJson", serializedStudentPayload, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData(" UNO ")]
    public void Invalid_options_cannot_shift_the_correct_index(string? invalidOption)
    {
        var item = new GeneratedExerciseItemOutput("MultipleChoice", "Easy", "Choose", null,
            "Explanation", ["uno", invalidOption!, "dos", "tres"], CorrectIndex: 2);
        Assert.False(ExerciseGeneratorRules.ValidateGeneratedSet(new([item]), 1, "MultipleChoice"));
    }

    [Theory]
    [InlineData("Mixed")]
    [InlineData("MultipleChoice")]
    public void Reordering_choices_does_not_make_a_new_question(string requestedType)
    {
        var item = new GeneratedExerciseItemOutput("MultipleChoice", "Easy", "Choose", null,
            "Explanation", ["uno", "dos", "tres"], CorrectIndex: 1);
        var repeated = item with { Prompt = " choose ", Options = ["DOS", " tres ", "uno"], CorrectIndex = 0 };
        Assert.False(ExerciseGeneratorRules.ValidateGeneratedSet(new([item, repeated]), 2, requestedType));
        var different = repeated with { Options = ["dos", "cuatro", "cinco"] };
        Assert.True(ExerciseGeneratorRules.ValidateGeneratedSet(new([item, different]), 2, requestedType));
        Assert.True(ExerciseGeneratorRules.ValidateGeneratedSet(new([item, repeated with { Prompt = "Count" }]), 2, requestedType));
    }

    [Fact]
    public async Task ExerciseGenerator_InvalidAiOutput_MarksValidationFailedAndBlocksSessionStart()
    {
        var (db, _, generator, provider, launcher) = await CreateHarnessAsync();
        await using var _ = db;
        var userId = Guid.NewGuid();

        provider.FaultMode = MockLlmFaultMode.InvalidJsonSchema;
        var outcome = await generator.GenerateSet.HandleAsync(
            userId,
            new GenerateExerciseSetRequest("Подорожі", "es", "uk", "A2", "MultipleChoice", Count: 5, RequestId: "gen-bad"),
            "trace-bad");

        var failure = Assert.IsType<DomainFailure>(outcome.Value);
        Assert.Equal(AiErrorCodes.SchemaValidationFailed, failure.GetCode());

        var job = Assert.Single(await db.GenerationJobs.Include(j => j.Exercises).ToListAsync());
        Assert.Equal(GenerationJobStatus.ValidationFailed, job.Status);
        Assert.Empty(job.Exercises);

        var startOutcome = await generator.StartPrivateSession.HandleAsync(userId, job.Id, "start-bad");
        Assert.IsType<DomainFailure>(startOutcome.Value);
        Assert.Equal(0, launcher.LaunchCount);
    }

    [Fact]
    public async Task ExerciseGenerator_StartPrivateSession_IsIdempotentWithSameStartKeyAndEnforcesIsolation()
    {
        var (db, _, generator, _, launcher) = await CreateHarnessAsync();
        await using var _ = db;
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var detail = Assert.IsType<ExerciseSetDetailDto>(
            (await generator.GenerateSet.HandleAsync(
                ownerId,
                new GenerateExerciseSetRequest("У кав'ярні", "es", "uk", "A1", "Mixed", Count: 5, RequestId: "gen-start"),
                "trace-s1")).Value);

        // Other user is blocked
        var forbiddenStart = await generator.StartPrivateSession.HandleAsync(otherUserId, detail.Job.Id, "k1");
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(forbiddenStart.Value).Value);

        // First start launches private session with all 5 exercises
        var firstStart = Assert.IsType<StartExerciseSetResponse>(
            (await generator.StartPrivateSession.HandleAsync(ownerId, detail.Job.Id, "start-key-1")).Value);
        Assert.False(firstStart.ReusedExistingSession);
        Assert.Equal(5, firstStart.ItemCount);
        Assert.Equal(1, launcher.LaunchCount);
        Assert.Equal(5, launcher.LastCommand?.Items.Count);

        // Repeated start with same key returns EXACT same SessionId without creating a duplicate session
        var secondStart = Assert.IsType<StartExerciseSetResponse>(
            (await generator.StartPrivateSession.HandleAsync(ownerId, detail.Job.Id, "start-key-1")).Value);
        Assert.True(secondStart.ReusedExistingSession);
        Assert.Equal(firstStart.SessionId, secondStart.SessionId);
        Assert.Equal(1, launcher.LaunchCount);

        // Editorial review submission keeps private exercises gated for approval
        var submitted = Assert.IsType<ExerciseSetDetailDto>(
            (await generator.SubmitForEditorialReview.HandleAsync(ownerId, detail.Job.Id)).Value);
        Assert.All(submitted.Exercises, ex => Assert.Equal("PendingEditorialReview", ex.ReviewStatus));
    }
}
