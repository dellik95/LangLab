using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ExerciseAttempt : Entity<Guid>
{
    private ExerciseAttempt() { }

    public Guid SessionId { get; private set; }
    public Guid SessionItemId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string SubmittedAnswerJson { get; private set; } = "{}";
    public double Score { get; private set; }
    public bool IsCorrect { get; private set; }
    public bool UsedHint { get; private set; }
    public bool AccentWarning { get; private set; }
    public string FeedbackJson { get; private set; } = "{}";
    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public static ExerciseAttempt Create(
        Guid sessionId,
        Guid sessionItemId,
        string requestId,
        string submittedAnswerJson,
        double score,
        bool isCorrect,
        bool usedHint,
        bool accentWarning,
        string feedbackJson,
        DateTimeOffset submittedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        SessionId = sessionId,
        SessionItemId = sessionItemId,
        RequestId = requestId.Trim(),
        SubmittedAnswerJson = submittedAnswerJson,
        Score = Math.Clamp(score, 0.0, 1.0),
        IsCorrect = isCorrect,
        UsedHint = usedHint,
        AccentWarning = accentWarning,
        FeedbackJson = feedbackJson,
        SubmittedAtUtc = submittedAtUtc
    };
}
