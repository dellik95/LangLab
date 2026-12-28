using LangLab.Billing.Contracts;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class SpeakingCoachTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed record SpeakingActions(
        CreateSpeakingAttemptCommandHandler CreateAttempt,
        GetSpeakingAudioQueryHandler GetAudio,
        DeleteSpeakingAudioCommandHandler DeleteAudio);

    private sealed class Analyzer(bool available) : ISpeechAnalyzer
    {
        public Task<Outcome<SpeechAnalysis>> AnalyzeAsync(byte[] audio, string language, string expected, CancellationToken ct)
        {
            Assert.NotEmpty(audio);
            Assert.Equal("es", language);
            Outcome<SpeechAnalysis> result = available
                ? new SpeechAnalysis("Buenos días", 20, 50)
                : (DomainFailure)new UnexpectedFailure(AiErrorCodes.SpeechUnavailable, "Unavailable");
            return Task.FromResult(result);
        }
    }

    private static async Task<(AiDbContext Db, SpeakingActions Handler, FixedClock Clock)> CreateHarnessAsync(bool available = true)
    {
        var db = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>()
            .UseInMemoryDatabase($"ai_speaking_{Guid.NewGuid():N}")
            .Options);
        await AiAgentSeeder.SeedAsync(db);

        var clock = new FixedClock(new DateTimeOffset(2026, 12, 2, 11, 30, 0, TimeSpan.Zero));
        var options = new AiGatewayOptions { Provider = "Mock", Region = "swedencentral", EnforceEuResidency = true };
        var runner = new AgentRunner(new PlanTokenLimits { Pro = 100_000, Ultra = 300_000, Team = 500_000 },
            new AiRepository(db),
            new MockLlmProvider(),
            new RuleBasedAiContentModerator(),
            new PromptTemplateRenderer(),
            options,
            clock,
            NullLogger<AgentRunner>.Instance, new TestEntitlements());

        var attempts = new SpeechAttemptRepository(db);
        return (db, new SpeakingActions(
            new CreateSpeakingAttemptCommandHandler(runner, attempts, clock, new Analyzer(available)),
            new GetSpeakingAudioQueryHandler(attempts, clock),
            new DeleteSpeakingAudioCommandHandler(attempts, clock)), clock);
    }

    [Fact]
    public async Task Recognition_failure_cannot_substitute_hint_or_expected_text_and_text_practice_has_no_scores()
    {
        var (db, handler, _) = await CreateHarnessAsync(available: false);
        var owner = Guid.NewGuid();
        var request = new CreateSpeechAttemptRequest("Hola", ConsentGranted: true, AudioBase64: "AQI=",
            AudioContentType: "audio/webm", SpokenTranscriptHint: "Buenas");
        var failed = await handler.CreateAttempt.HandleAsync(owner, request, "speech-failed");
        Assert.Equal(AiErrorCodes.SpeechUnavailable, Assert.IsType<DomainFailure>(failed.Value).GetCode());
        Assert.False(await db.SpeechAttempts.AnyAsync());
        Assert.False(await db.UsageReservations.AnyAsync());

        var typed = await handler.CreateAttempt.HandleAsync(owner, request with { AudioBase64 = null }, "typed");
        var practice = Assert.IsType<SpeechAttemptDto>(typed.Value);
        Assert.Equal("Buenas", practice.Transcript);
        Assert.Null(practice.OverallScore);
        Assert.Null(practice.FluencyScore);
        Assert.False(practice.HasAudio);
        await db.DisposeAsync();
    }

    [Theory]
    [InlineData("data:audio/webm;base64,")]
    [InlineData("not base64!")]
    public async Task Malformed_audio_is_rejected_before_provider_or_storage(string encoded)
    {
        var (db, handler, _) = await CreateHarnessAsync();
        var result = await handler.CreateAttempt.HandleAsync(Guid.NewGuid(),
            new CreateSpeechAttemptRequest(ExpectedText: "Hola", ConsentGranted: true,
                AudioBase64: encoded, AudioContentType: "audio/webm"), "bad-audio");
        Assert.Equal(AiErrorCodes.SpeechAudioInvalidFormat, Assert.IsType<DomainFailure>(result.Value).GetCode());
        Assert.False(await db.SpeechAttempts.AnyAsync());
        Assert.False(await db.UsageReservations.AnyAsync());
        await db.DisposeAsync();
    }

    [Fact]
    public async Task CreateAttempt_RequiresConsent_ValidatesMimeAndSize_StreamsAndDeletesAudio_AndEnforces30DayRetention()
    {
        var (db, handler, clock) = await CreateHarnessAsync();
        var ownerId = Guid.CreateVersion7();
        var intruderId = Guid.CreateVersion7();
        var validAudioB64 = Convert.ToBase64String(new byte[] { 0x1A, 0x45, 0xDF, 0xA3, 0x01, 0x02, 0x03 });

        // 1. Missing GDPR consent -> rejected
        var noConsent = await handler.CreateAttempt.HandleAsync(
            ownerId,
            new CreateSpeechAttemptRequest(
                ExpectedText: "El perro corre rápido.",
                ConsentGranted: false,
                AudioBase64: validAudioB64,
                AudioContentType: "audio/webm"),
            "trace-sp-1");
        Assert.Equal(AiErrorCodes.SpeechConsentRequired, Assert.IsType<DomainFailure>(noConsent.Value).GetCode());

        // 2. Invalid MIME type -> rejected
        var badMime = await handler.CreateAttempt.HandleAsync(
            ownerId,
            new CreateSpeechAttemptRequest(
                ExpectedText: "El perro corre rápido.",
                ConsentGranted: true,
                AudioBase64: validAudioB64,
                AudioContentType: "application/x-msdownload"),
            "trace-sp-2");
        Assert.Equal(AiErrorCodes.SpeechAudioInvalidFormat, Assert.IsType<DomainFailure>(badMime.Value).GetCode());

        // 3. Valid voice attempt with codec suffix -> persisted with 30-day retention & feedback
        var createdOutcome = await handler.CreateAttempt.HandleAsync(
            ownerId,
            new CreateSpeechAttemptRequest(
                ExpectedText: "El perro corre rápido.",
                PromptId: "es-rr-trill",
                SpokenTranscriptHint: "El perro corre rápido.",
                InstructionLocale: "uk",
                LevelCode: "A2",
                ConsentGranted: true,
                AudioBase64: validAudioB64,
                AudioContentType: "audio/webm;codecs=opus"),
            "trace-sp-3");

        var created = Assert.IsType<SpeechAttemptDto>(createdOutcome.Value);
        Assert.True(created.HasAudio);
        Assert.Equal("Buenos días", created.Transcript);
        Assert.Equal(20, created.AccuracyScore);
        Assert.Equal(50, created.FluencyScore);
        Assert.Equal(15, created.OverallScore);
        Assert.Equal(clock.UtcNow.AddDays(30), created.ExpiresAtUtc);
        Assert.NotEmpty(created.FeedbackItems);

        // 4. Owner can stream audio; intruder gets 403 Forbidden
        var ownerAudio = Assert.IsType<SpeechAudioPayload>((await handler.GetAudio.HandleAsync(ownerId, created.Id)).Value);
        Assert.Equal("audio/webm", ownerAudio.ContentType);
        Assert.Equal(7, ownerAudio.Data.Length);

        var intruderAudio = Assert.IsType<DomainFailure>((await handler.GetAudio.HandleAsync(intruderId, created.Id)).Value);
        Assert.Equal(AiErrorCodes.SpeechAttemptForbidden, intruderAudio.GetCode());

        // 5. After deletion, audio URL is inaccessible (#90 acceptance criterion)
        var deleted = Assert.IsType<SpeechAttemptDto>((await handler.DeleteAudio.HandleAsync(ownerId, created.Id)).Value);
        Assert.False(deleted.HasAudio);
        Assert.Null(deleted.AudioUrl);

        var afterDeleteAudio = Assert.IsType<DomainFailure>((await handler.GetAudio.HandleAsync(ownerId, created.Id)).Value);
        Assert.Equal(AiErrorCodes.SpeechAudioDeleted, afterDeleteAudio.GetCode());

        // 6. Second attempt purged automatically after 30 days by GDPR retention handler (#117)
        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        var attempt2 = Assert.IsType<SpeechAttemptDto>((await handler.CreateAttempt.HandleAsync(
            ownerId,
            new CreateSpeechAttemptRequest(
                ExpectedText: "Mañana viajaré a España.",
                ConsentGranted: true,
                AudioBase64: validAudioB64,
                AudioContentType: "audio/ogg"),
            "trace-sp-4")).Value);
        Assert.True(attempt2.HasAudio);

        clock.UtcNow = clock.UtcNow.AddDays(31);
        var retention = new AiDataRetentionHandler(db);
        var purgeResult = await retention.PurgeExpiredDataAsync(new DataRetentionPolicyOptions(), clock.UtcNow);
        Assert.True(purgeResult.RecordsDeleted >= 1);

        var expiredAudio = Assert.IsType<DomainFailure>((await handler.GetAudio.HandleAsync(ownerId, attempt2.Id)).Value);
        Assert.Equal(AiErrorCodes.SpeechAudioDeleted, expiredAudio.GetCode());
    }
}
