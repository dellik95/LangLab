using System.Text.Json;
using LangLab.Content.Application.Features.Learning.Exercises;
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
}
