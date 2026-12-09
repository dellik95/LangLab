using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Domain.Entities;

public sealed record StreakCalculationResult(
    int CurrentStreak,
    int LongestStreak,
    DateOnly LastActivityLocalDate,
    int StreakFreezes);

/// <summary>
/// Pure timezone-aware streak calculator supporting DST transitions, same-day idempotency,
/// and Streak Freeze protection (earned at 5/7 weekly active days, max 2 banked).
/// </summary>
public static class StreakCalculator
{
    public static DateOnly ToLocalDate(DateTimeOffset utcInstant, string? timezoneId)
    {
        var tz = ResolveTimeZone(timezoneId);
        var local = TimeZoneInfo.ConvertTime(utcInstant, tz);
        return DateOnly.FromDateTime(local.DateTime);
    }

    public static TimeZoneInfo ResolveTimeZone(string? timezoneId)
    {
        if (string.IsNullOrWhiteSpace(timezoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timezoneId.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static StreakCalculationResult Calculate(
        DateOnly? previousDate,
        int currentStreak,
        int longestStreak,
        int currentFreezes,
        DateOnly activityDate,
        int distinctActiveDaysInLast7Days)
    {
        var freezes = Math.Clamp(currentFreezes, 0, ContentLimits.MaxStreakFreezes);

        if (previousDate is null)
        {
            var initialStreak = 1;
            var initialLongest = Math.Max(longestStreak, initialStreak);
            return new StreakCalculationResult(initialStreak, initialLongest, activityDate, freezes);
        }

        var deltaDays = activityDate.DayNumber - previousDate.Value.DayNumber;

        // Same local day or out-of-order past event: never double-count or regress streak
        if (deltaDays <= 0)
        {
            return new StreakCalculationResult(
                Math.Max(1, currentStreak),
                Math.Max(longestStreak, Math.Max(1, currentStreak)),
                previousDate.Value,
                freezes);
        }

        int nextStreak;
        if (deltaDays == 1)
        {
            nextStreak = currentStreak + 1;
        }
        else if (deltaDays == 2 && freezes > 0)
        {
            // Consume 1 banked Streak Freeze to bridge a single missed day
            freezes--;
            nextStreak = currentStreak + 1;
        }
        else
        {
            nextStreak = 1;
        }

        // Earn 1 Streak Freeze upon hitting 5 active days in the 7-day rolling window (max 2 banked)
        if (distinctActiveDaysInLast7Days >= ContentLimits.WeeklyDaysForFreezeReward &&
            freezes < ContentLimits.MaxStreakFreezes)
        {
            freezes++;
        }

        var nextLongest = Math.Max(longestStreak, nextStreak);
        return new StreakCalculationResult(nextStreak, nextLongest, activityDate, freezes);
    }

    /// <summary>
    /// Computes effective visible streak at "todayLocalDate" so stale broken streaks display as 0
    /// unless covered by a banked freeze or active today/yesterday.
    /// </summary>
    public static int ComputeEffectiveStreak(
        DateOnly? lastActivityLocalDate,
        int storedStreak,
        int streakFreezes,
        DateOnly todayLocalDate)
    {
        if (lastActivityLocalDate is null || storedStreak <= 0)
        {
            return 0;
        }

        var gap = todayLocalDate.DayNumber - lastActivityLocalDate.Value.DayNumber;
        if (gap <= 1)
        {
            return storedStreak;
        }

        if (gap == 2 && streakFreezes > 0)
        {
            return storedStreak;
        }

        return 0;
    }
}
