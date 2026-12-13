using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class UserDailyChallenge : Entity<Guid>
{
    private UserDailyChallenge() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid ChallengeId { get; private set; }
    public DateOnly LocalDate { get; private set; }
    public int ProgressValue { get; private set; }
    public int TargetValue { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public int XpAwarded { get; private set; }

    public bool IsCompleted => CompletedAtUtc.HasValue;

    public static UserDailyChallenge Create(
        Guid userId,
        LanguageCode targetLanguage,
        Guid challengeId,
        DateOnly localDate,
        int progressValue,
        int targetValue,
        int xpReward,
        DateTimeOffset nowUtc)
    {
        var clamped = Math.Max(0, progressValue);
        var completed = clamped >= targetValue;
        return new UserDailyChallenge
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            ChallengeId = challengeId,
            LocalDate = localDate,
            ProgressValue = clamped,
            TargetValue = Math.Max(1, targetValue),
            CompletedAtUtc = completed ? nowUtc : null,
            XpAwarded = completed ? xpReward : 0
        };
    }

    public bool SyncProgress(int newProgress, int targetValue, int xpReward, DateTimeOffset nowUtc)
    {
        ProgressValue = Math.Max(ProgressValue, Math.Max(0, newProgress));
        TargetValue = Math.Max(1, targetValue);
        if (!CompletedAtUtc.HasValue && ProgressValue >= TargetValue)
        {
            CompletedAtUtc = nowUtc;
            XpAwarded = Math.Max(0, xpReward);
            return true;
        }

        return false;
    }
}
