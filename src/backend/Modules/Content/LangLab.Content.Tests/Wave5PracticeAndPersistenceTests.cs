using System.Text.Json;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Placement;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class Wave5PracticeAndPersistenceTests
{
    private readonly ExerciseGradingService _grading = new(
        new LanguageNormalizerRegistry([new SpanishTextNormalizer()]));

    [Fact]
    public void GradeConjugation_PartialScoreAndAccentWarning()
    {
        var key = JsonSerializer.Serialize(new
        {
            rows = new[]
            {
                new { pronoun = "yo", acceptedAnswers = new[] { "hablo" } },
                new { pronoun = "tú", acceptedAnswers = new[] { "hablas" } },
                new { pronoun = "nosotros", acceptedAnswers = new[] { "hablamos" } },
                new { pronoun = "vosotros", acceptedAnswers = new[] { "habláis" } }
            }
        });

        using var submitted = JsonDocument.Parse("""{"answers":["hablo","hablas","hablamos","hablais"]}""");
        var outcome = _grading.Grade(
            ExerciseType.Conjugation,
            "es",
            AccentPolicy.Lenient,
            null,
            key,
            "Presente de Indicativo",
            submitted.RootElement,
            usedHint: false);

        var result = Assert.IsType<GradeResultDto>(outcome.Value);
        Assert.True(result.IsCorrect);
        Assert.True(result.AccentWarning);
        Assert.Equal(1.0, result.Score);
        Assert.Equal(4, result.ItemFeedback.Count);
    }

    [Fact]
    public void GradeDictation_ReturnsTranscriptAndLenientMatch()
    {
        var key = JsonSerializer.Serialize(new
        {
            audioText = "Buenos días, quiero un café.",
            acceptedAnswers = new[] { "Buenos días, quiero un café." }
        });

        using var submitted = JsonDocument.Parse("""{"text":"Buenos dias quiero un cafe"}""");
        var outcome = _grading.Grade(
            ExerciseType.Dictation,
            "es",
            AccentPolicy.Lenient,
            null,
            key,
            "Dictation explanation",
            submitted.RootElement,
            usedHint: false);

        var result = Assert.IsType<GradeResultDto>(outcome.Value);
        Assert.True(result.IsCorrect);
        Assert.True(result.AccentWarning);
        Assert.Equal("Buenos días, quiero un café.", result.Transcript);
    }

    [Fact]
    public void GradeReadingComprehension_AwardsPartialCredit()
    {
        var key = JsonSerializer.Serialize(new
        {
            questions = new[]
            {
                new { correctIndex = 1, correctText = "Librería" },
                new { correctIndex = 2, correctText = "Gratis" }
            }
        });

        using var submitted = JsonDocument.Parse("""{"answers":[1,0]}""");
        var outcome = _grading.Grade(
            ExerciseType.ReadingComprehension,
            "es",
            AccentPolicy.Lenient,
            null,
            key,
            "Reading explanation",
            submitted.RootElement,
            usedHint: false);

        var result = Assert.IsType<GradeResultDto>(outcome.Value);
        Assert.False(result.IsCorrect);
        Assert.Equal(0.5, result.Score);
        Assert.True(result.ItemFeedback[0].IsCorrect);
        Assert.False(result.ItemFeedback[1].IsCorrect);
    }

    [Fact]
    public void GradeErrorCorrection_MatchesCorrectedFragmentOrFullSentence()
    {
        var key = JsonSerializer.Serialize(new
        {
            acceptedAnswers = new[] { "Yo soy estudiante." },
            errorSpan = "estoy",
            correctedFragment = "soy"
        });

        using var submitted = JsonDocument.Parse("""{"correctedText":"soy"}""");
        var outcome = _grading.Grade(
            ExerciseType.ErrorCorrection,
            "es",
            AccentPolicy.Lenient,
            null,
            key,
            "Use ser for professions",
            submitted.RootElement,
            usedHint: false);

        var result = Assert.IsType<GradeResultDto>(outcome.Value);
        Assert.True(result.IsCorrect);
        Assert.Equal(1.0, result.Score);
    }

    [Fact]
    public async Task AdaptivePlacement_AdaptsBandUpAndPersistsResult()
    {
        var repo = new InMemoryPlacementRepo();
        var handler = new PlacementPersistenceHandler(repo);
        var userId = Guid.NewGuid();

        var started = await handler.StartOrResumeAsync(userId, new StartPlacementAttemptRequest("es", "uk"));
        Assert.Equal("A2", started.CurrentBand);
        Assert.NotNull(started.NextQuestion);

        // Answer first A2 question correctly (es-a2-1 -> correctIndex = 1)
        var afterFirstOutcome = await handler.SubmitAnswerAsync(
            userId,
            started.AttemptId,
            new SubmitPlacementAnswerRequest(started.NextQuestion!.Id, SelectedOptionIndex: 1));

        var afterFirst = Assert.IsType<PlacementAttemptDto>(afterFirstOutcome.Value);
        Assert.Equal(1, afterFirst.AnsweredCount);
        Assert.Equal("B1", afterFirst.CurrentBand);

        var finishedOutcome = await handler.FinishAsync(userId, started.AttemptId, new FinishPlacementAttemptRequest());
        var finished = Assert.IsType<PlacementAttemptDto>(finishedOutcome.Value);
        Assert.Equal(PlacementAttemptStatus.Completed, finished.Status);
        Assert.False(string.IsNullOrWhiteSpace(finished.RecommendedLevel));
        Assert.Equal(100, finished.ScorePercent);
    }

    private sealed class InMemoryPlacementRepo : IPlacementRepository
    {
        private readonly List<PlacementAttempt> _attempts = [];

        public Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.SingleOrDefault(a => a.Id == id));

        public Task<PlacementAttempt?> FindLatestActiveAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.FirstOrDefault(a => a.UserId == userId && a.TargetLanguage == targetLanguage && a.Status == PlacementAttemptStatus.InProgress));

        public Task<PlacementAttempt?> FindLatestAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
            Task.FromResult(_attempts.LastOrDefault(a => a.UserId == userId && a.TargetLanguage == targetLanguage));

        public Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default)
        {
            _attempts.Add(attempt);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
