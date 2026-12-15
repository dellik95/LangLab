using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class UserLanguageStats : Entity<Guid>, ILanguageScoped
{
    private UserLanguageStats() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public int TotalXp { get; private set; }
    public int CurrentStreak { get; private set; }
    public int LongestStreak { get; private set; }
    public DateOnly? LastActivityLocalDate { get; private set; }
    public int StreakFreezes { get; private set; }
    public int CompletedLessonsCount { get; private set; }
    public int TotalStudySeconds { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static UserLanguageStats Create(Guid userId, LanguageCode targetLanguage, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        TotalXp = 0,
        CurrentStreak = 0,
        LongestStreak = 0,
        LastActivityLocalDate = null,
        StreakFreezes = 0,
        CompletedLessonsCount = 0,
        TotalStudySeconds = 0,
        UpdatedAtUtc = nowUtc
    };

    // Historical logs can be incomplete after retention. Never subtract from a confirmed aggregate.
    public void RestoreMinimumTotals(int points, int lessons, int seconds, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        ArgumentOutOfRangeException.ThrowIfNegative(lessons);
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        TotalXp = Math.Max(TotalXp, points);
        CompletedLessonsCount = Math.Max(CompletedLessonsCount, lessons);
        TotalStudySeconds = Math.Max(TotalStudySeconds, seconds);
        UpdatedAtUtc = now;
    }

    public void ApplyXp(int delta, DateTimeOffset nowUtc)
    {
        if (delta > 0)
        {
            TotalXp += delta;
        }

        UpdatedAtUtc = nowUtc;
    }

    public void RecordStudyDuration(int seconds, DateTimeOffset nowUtc)
    {
        if (seconds > 0)
        {
            TotalStudySeconds += Math.Min(seconds, ContentLimits.MaxActiveIntervalSeconds);
        }

        UpdatedAtUtc = nowUtc;
    }

    public void IncrementCompletedLessons(DateTimeOffset nowUtc)
    {
        CompletedLessonsCount++;
        UpdatedAtUtc = nowUtc;
    }

    public void ApplyStreakUpdate(
        DateOnly activityLocalDate,
        int distinctActiveDaysInLast7Days,
        DateTimeOffset nowUtc)
    {
        var result = StreakCalculator.Calculate(
            LastActivityLocalDate,
            CurrentStreak,
            LongestStreak,
            StreakFreezes,
            activityLocalDate,
            distinctActiveDaysInLast7Days);

        CurrentStreak = result.CurrentStreak;
        LongestStreak = result.LongestStreak;
        LastActivityLocalDate = result.LastActivityLocalDate;
        StreakFreezes = result.StreakFreezes;
        UpdatedAtUtc = nowUtc;
    }
}
