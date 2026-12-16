using LangLab.Content.Contracts;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Placement;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class ExerciseGradingAndLearningProgressTests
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
    public async Task Placement_ProgressesFromCardsToWriting_AndReusesCompletedAssessment()
    {
        var repo = new InMemoryPlacementRepo();
        var assessor = new RecordingAssessor();
        var startOrResumePlacementAttemptCommand = new StartOrResumePlacementAttemptCommandHandler(repo);
        var finishPlacementAttemptCommand = new FinishPlacementAttemptCommandHandler(repo, assessor);
        var submitPlacementAnswerCommand = new SubmitPlacementAnswerCommandHandler(repo);
        var user = Guid.NewGuid();
        string[] userGoals = ["work", "travel"];

        var attempt = await startOrResumePlacementAttemptCommand.HandleAsync(user, new("es", "uk", Goals: userGoals));
        Assert.Equal("A2", attempt.CurrentBand);
        Assert.Equal(18, attempt.TotalPlannedQuestions);
        Assert.IsType<DomainFailure>((await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null)).Value);

        var kinds = new List<string>();
        var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (attempt.NextQuestion is { } q)
        {
            kinds.Add(q.Kind);
            skills.Add(q.Skill);
            var input = q.Kind switch
            {
                "cards" or "choice" => new SubmitPlacementAnswerRequest(q.Id, 0),
                "gap" => new(q.Id, ResponseText: "gustan"),
                "phrase" => new(q.Id, Skipped: true),
                _ => new(q.Id, ResponseText: "Yo recomendaría comparar las alternativas.")
            };
            var updated = (await submitPlacementAnswerCommand.HandleAsync(user, attempt.AttemptId, input, userGoals: userGoals)).Value;
            Assert.IsType<PlacementAttemptDto>(updated);
            attempt = await startOrResumePlacementAttemptCommand.HandleAsync(user, new("es", "uk", Goals: userGoals));
        }

        Assert.Equal(18, kinds.Count);
        Assert.Equal("phrase", kinds[^2]);
        Assert.Equal("writing", kinds[^1]);
        Assert.True(skills.Count >= 4, "Adaptive test must cover multiple language skills.");

        var result = Assert.IsType<PlacementAttemptDto>((await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null, userGoals: userGoals)).Value);
        Assert.Equal("B2", result.RecommendedLevel);
        Assert.True(result.UsedAiEvaluation);
        Assert.Equal(16, result.Breakdown.Sum(b => b.Total));
        await finishPlacementAttemptCommand.HandleAsync(user, attempt.AttemptId, null, userGoals: userGoals);
        Assert.Equal(1, assessor.Calls);
    }

    private sealed class RecordingAssessor : IPlacementAssessor
    {
        public int Calls;
        public Task<Outcome<PlacementFeedback>> AssessAsync(PlacementAssessmentContext attempt, string objectiveLevel,
            IReadOnlyList<PlacementEvidence> responses, string? selfNote, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(18, responses.Count);
            Assert.NotNull(attempt.Goals);
            Assert.Contains("work", attempt.Goals!);
            Assert.Null(responses[^2].Answer);
            Assert.Equal("Yo recomendaría comparar las alternativas.", responses[^1].Answer);
            return Task.FromResult<Outcome<PlacementFeedback>>(new PlacementFeedback("B2", "Summary", ["Strength"], ["Focus"]));
        }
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
