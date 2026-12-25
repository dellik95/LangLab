using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Placement.Domain.Enums;
using LangLab.Placement.Domain.Events;

namespace LangLab.Placement.Domain.Entities;

public sealed class PlacementAttempt : Entity<Guid>
{
    private readonly List<PlacementAnswer> _answers = [];

    private PlacementAttempt() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = "uk";
    public PlacementAttemptStatus Status { get; private set; } = PlacementAttemptStatus.InProgress;
    public int AssessmentRetries { get; private set; }
    public void RetryAssessment() => AssessmentRetries++;
    public void SetCurrentBand(string band)
    {
        if (!string.IsNullOrWhiteSpace(band))
        {
            CurrentBand = band.Trim().ToUpperInvariant();
        }
    }

    public int BankVersion { get; private set; }
    public bool UsedAiEvaluation { get; private set; }
    public string CurrentBand { get; private set; } = string.Empty;
    public int TotalPlannedQuestions { get; private set; }
    public string? RecommendedLevel { get; private set; }
    public int ScorePercent { get; private set; }
    public int CorrectCount { get; private set; }
    public string? Summary { get; private set; }
    public string StrengthsJson { get; private set; } = "[]";
    public string FocusAreasJson { get; private set; } = "[]";
    public string BreakdownJson { get; private set; } = "[]";
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<PlacementAnswer> Answers => _answers;

    public static PlacementAttempt Create(
        Guid userId,
        LanguageCode targetLanguage,
        string instructionLocale,
        int bankVersion,
        string startingBand,
        int totalPlannedQuestions,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        InstructionLocale = string.Equals(instructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
        Status = PlacementAttemptStatus.InProgress,
        BankVersion = bankVersion,
        CurrentBand = startingBand,
        TotalPlannedQuestions = Math.Clamp(totalPlannedQuestions, 4, 30),
        StartedAtUtc = nowUtc
    };

    public PlacementAnswer RecordAnswer(
        string questionId,
        string levelBand,
        string skill,
        int selectedOptionIndex,
        bool isCorrect,
        string nextBand,
        DateTimeOffset nowUtc,
        string? responseText = null)
    {
        var answer = PlacementAnswer.Create(Id, questionId, levelBand, skill, selectedOptionIndex, isCorrect, nowUtc, responseText);
        _answers.Add(answer);
        CurrentBand = nextBand;
        return answer;
    }

    public void Complete(
        string recommendedLevel,
        int scorePercent,
        int correctCount,
        string summary,
        string strengthsJson,
        string focusAreasJson,
        string breakdownJson,
        DateTimeOffset nowUtc)
    {
        Status = PlacementAttemptStatus.Completed;
        UsedAiEvaluation = true;
        RecommendedLevel = recommendedLevel;
        ScorePercent = Math.Clamp(scorePercent, 0, 100);
        CorrectCount = Math.Max(0, correctCount);
        Summary = summary;
        StrengthsJson = strengthsJson;
        FocusAreasJson = focusAreasJson;
        BreakdownJson = breakdownJson;
        CompletedAtUtc = nowUtc;

        RaiseDomainEvent(new PlacementAttemptCompletedDomainEvent(
            Guid.CreateVersion7(),
            Id,
            UserId,
            TargetLanguage.Value,
            recommendedLevel,
            ScorePercent,
            nowUtc));
    }

    public void Abandon()
    {
        if (Status == PlacementAttemptStatus.InProgress)
        {
            Status = PlacementAttemptStatus.Abandoned;
        }
    }
}
