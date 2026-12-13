using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class GeneratedExercise : Entity<Guid>
{
    private GeneratedExercise() { }

    public Guid JobId { get; private set; }
    public int Position { get; private set; }
    public string ExerciseType { get; private set; } = "MultipleChoice";
    public string Difficulty { get; private set; } = "Medium";
    public string AccentPolicy { get; private set; } = "Lenient";
    public string? Direction { get; private set; }
    public string Topic { get; private set; } = string.Empty;
    public string Prompt { get; private set; } = string.Empty;
    public string? Hint { get; private set; }
    public string Explanation { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string AnswerKeyJson { get; private set; } = "{}";
    public string AiAuthorAttribution { get; private set; } = string.Empty;
    public GeneratedExerciseReviewStatus ReviewStatus { get; private set; } = GeneratedExerciseReviewStatus.Private;

    public static GeneratedExercise Create(
        Guid jobId,
        int position,
        string exerciseType,
        string difficulty,
        string accentPolicy,
        string? direction,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        string aiAuthorAttribution) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            JobId = jobId,
            Position = position,
            ExerciseType = exerciseType.Trim(),
            Difficulty = difficulty.Trim(),
            AccentPolicy = accentPolicy.Trim(),
            Direction = string.IsNullOrWhiteSpace(direction) ? null : direction.Trim(),
            Topic = topic.Trim(),
            Prompt = prompt.Trim(),
            Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim(),
            Explanation = explanation.Trim(),
            PayloadJson = payloadJson,
            AnswerKeyJson = answerKeyJson,
            AiAuthorAttribution = aiAuthorAttribution.Trim(),
            ReviewStatus = GeneratedExerciseReviewStatus.Private
        };

    public void SubmitForEditorialReview()
    {
        if (ReviewStatus == GeneratedExerciseReviewStatus.Private)
        {
            ReviewStatus = GeneratedExerciseReviewStatus.PendingEditorialReview;
        }
    }
}
