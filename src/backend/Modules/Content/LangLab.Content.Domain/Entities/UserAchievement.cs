using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class UserAchievement : Entity<Guid>
{
    private UserAchievement() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid AchievementId { get; private set; }
    public int ProgressValue { get; private set; }
    public int TargetValue { get; private set; }
    public DateTimeOffset? UnlockedAtUtc { get; private set; }
    public int XpAwarded { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public bool IsUnlocked => UnlockedAtUtc.HasValue;

    public static UserAchievement Create(
        Guid userId,
        LanguageCode targetLanguage,
        Guid achievementId,
        int progressValue,
        int targetValue,
        int xpReward,
        DateTimeOffset nowUtc)
    {
        var clamped = Math.Max(0, progressValue);
        var unlocked = clamped >= targetValue;
        return new UserAchievement
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            AchievementId = achievementId,
            ProgressValue = clamped,
            TargetValue = Math.Max(1, targetValue),
            UnlockedAtUtc = unlocked ? nowUtc : null,
            XpAwarded = unlocked ? xpReward : 0,
            UpdatedAtUtc = nowUtc
        };
    }

    public bool SyncProgress(int newProgress, int targetValue, int xpReward, DateTimeOffset nowUtc)
    {
        ProgressValue = Math.Max(ProgressValue, Math.Max(0, newProgress));
        TargetValue = Math.Max(1, targetValue);
        UpdatedAtUtc = nowUtc;

        if (!UnlockedAtUtc.HasValue && ProgressValue >= TargetValue)
        {
            UnlockedAtUtc = nowUtc;
            XpAwarded = Math.Max(0, xpReward);
            return true;
        }

        return false;
    }
}
