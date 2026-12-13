using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ExerciseSessionItem : Entity<Guid>
{
    private ExerciseSessionItem() { }

    public Guid SessionId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int ExerciseVersion { get; private set; } = 1;
    public ExerciseType ExerciseType { get; private set; }
    public AccentPolicy AccentPolicy { get; private set; } = AccentPolicy.Lenient;
    public int Position { get; private set; } = 1;
    public string PromptSnapshotJson { get; private set; } = "{}";
    public string AnswerKeySnapshotJson { get; private set; } = "{}";
    public bool IsAnswered { get; private set; }
    public bool IsCorrect { get; private set; }
    public bool IsSkipped { get; private set; }
    public double Score { get; private set; }
    public bool UsedHint { get; private set; }
    public bool AccentWarning { get; private set; }
    public string GradeStatus { get; private set; } = "Graded";
    public string? DraftAnswerJson { get; private set; }
    public string? LastFeedbackJson { get; private set; }

    public static ExerciseSessionItem Create(
        Guid sessionId,
        Guid exerciseId,
        int exerciseVersion,
        ExerciseType exerciseType,
        AccentPolicy accentPolicy,
        string promptSnapshotJson,
        string answerKeySnapshotJson,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        SessionId = sessionId,
        ExerciseId = exerciseId,
        ExerciseVersion = exerciseVersion,
        ExerciseType = exerciseType,
        AccentPolicy = accentPolicy,
        Position = Math.Max(1, position),
        PromptSnapshotJson = promptSnapshotJson,
        AnswerKeySnapshotJson = answerKeySnapshotJson,
        GradeStatus = "Pending"
    };

    public void RecordEvaluation(bool isCorrect, double score, bool usedHint, bool accentWarning, string feedbackJson)
    {
        IsAnswered = true;
        IsSkipped = false;
        IsCorrect = isCorrect;
        Score = Math.Clamp(score, 0.0, 1.0);
        UsedHint = usedHint;
        AccentWarning = accentWarning;
        GradeStatus = "Graded";
        DraftAnswerJson = null;
        LastFeedbackJson = feedbackJson;
    }

    public void RecordProviderUnavailable(string draftAnswerJson, string feedbackJson)
    {
        IsAnswered = false;
        IsSkipped = false;
        GradeStatus = "ProviderUnavailable";
        DraftAnswerJson = draftAnswerJson;
        LastFeedbackJson = feedbackJson;
    }

    public void MarkSkipped(string? feedbackJson = null)
    {
        IsAnswered = true;
        IsSkipped = true;
        IsCorrect = false;
        Score = 0.0;
        GradeStatus = "Skipped";
        LastFeedbackJson = feedbackJson ?? LastFeedbackJson;
    }
}
