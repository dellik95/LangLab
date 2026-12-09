using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Domain.Entities;

public enum MistakeSourceType
{
    PracticeExercise = 0,
    SrsCard = 1
}

public sealed class UserMistake : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; } = LanguageCode.FromTrusted(SpanishLanguageSeed.Code);
    public MistakeSourceType SourceType { get; private set; }
    public Guid SourceId { get; private set; }
    public string PromptPreview { get; private set; } = string.Empty;
    public string ExpectedAnswer { get; private set; } = string.Empty;
    public string? LastSubmittedAnswer { get; private set; }
    public int WrongCount { get; private set; }
    public int ConsecutiveCorrectCount { get; private set; }
    public DateTimeOffset LastMistakeAtUtc { get; private set; }
    public DateTimeOffset? MasteredAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsActive => MasteredAtUtc is null;

    private UserMistake() { }

    public static UserMistake Create(
        Guid userId,
        LanguageCode targetLanguage,
        MistakeSourceType sourceType,
        Guid sourceId,
        string promptPreview,
        string expectedAnswer,
        string? submittedAnswer,
        DateTimeOffset nowUtc)
    {
        return new UserMistake
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            SourceType = sourceType,
            SourceId = sourceId,
            PromptPreview = Truncate(promptPreview, MistakeLimits.PromptPreviewMaxLength),
            ExpectedAnswer = Truncate(expectedAnswer, MistakeLimits.AnswerPreviewMaxLength),
            LastSubmittedAnswer = string.IsNullOrWhiteSpace(submittedAnswer)
                ? null
                : Truncate(submittedAnswer, MistakeLimits.AnswerPreviewMaxLength),
            WrongCount = 1,
            ConsecutiveCorrectCount = 0,
            LastMistakeAtUtc = nowUtc,
            MasteredAtUtc = null,
            CreatedAtUtc = nowUtc
        };
    }

    public void RecordMistake(
        string? promptPreview,
        string? expectedAnswer,
        string? submittedAnswer,
        DateTimeOffset nowUtc)
    {
        if (!string.IsNullOrWhiteSpace(promptPreview))
        {
            PromptPreview = Truncate(promptPreview, MistakeLimits.PromptPreviewMaxLength);
        }
        if (!string.IsNullOrWhiteSpace(expectedAnswer))
        {
            ExpectedAnswer = Truncate(expectedAnswer, MistakeLimits.AnswerPreviewMaxLength);
        }
        LastSubmittedAnswer = string.IsNullOrWhiteSpace(submittedAnswer)
            ? LastSubmittedAnswer
            : Truncate(submittedAnswer, MistakeLimits.AnswerPreviewMaxLength);

        WrongCount++;
        ConsecutiveCorrectCount = 0;
        MasteredAtUtc = null;
        LastMistakeAtUtc = nowUtc;
    }

    public bool RecordCorrectReview(DateTimeOffset nowUtc)
    {
        if (MasteredAtUtc is not null)
        {
            return true;
        }

        ConsecutiveCorrectCount++;
        if (ConsecutiveCorrectCount >= MistakeLimits.MasteryRequiredConsecutiveCorrect)
        {
            MasteredAtUtc = nowUtc;
            return true;
        }

        return false;
    }

    private static string Truncate(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
