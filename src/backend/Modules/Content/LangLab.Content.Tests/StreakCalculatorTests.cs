using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class StreakCalculatorTests
{
    [Fact]
    public void ToLocalDate_HandlesDstSpringForwardAndFallBackAndTimezoneBoundary()
    {
        // 2026-03-28 23:30 UTC is already 2026-03-29 01:30 in Europe/Kyiv (UTC+2 before DST spring-forward)
        var beforeDstUtc = new DateTimeOffset(2026, 3, 28, 23, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 3, 29), StreakCalculator.ToLocalDate(beforeDstUtc, "Europe/Kyiv"));
        Assert.Equal(new DateOnly(2026, 3, 28), StreakCalculator.ToLocalDate(beforeDstUtc, "UTC"));

        // 2026-10-25 22:30 UTC is already 2026-10-26 00:30 in Europe/Kyiv (after fall-back to UTC+2)
        var afterFallBackUtc = new DateTimeOffset(2026, 10, 25, 22, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateOnly(2026, 10, 26), StreakCalculator.ToLocalDate(afterFallBackUtc, "Europe/Kyiv"));

        // Unknown timezone falls back safely to UTC
        Assert.Equal(new DateOnly(2026, 3, 28), StreakCalculator.ToLocalDate(beforeDstUtc, "Invalid/Zone_XYZ"));
    }

    [Fact]
    public void Calculate_FirstActivityAndSameDayIdempotency()
    {
        var day1 = new DateOnly(2026, 5, 10);

        var first = StreakCalculator.Calculate(
            previousDate: null,
            currentStreak: 0,
            longestStreak: 0,
            currentFreezes: 0,
            activityDate: day1,
            distinctActiveDaysInLast7Days: 1);

        Assert.Equal(1, first.CurrentStreak);
        Assert.Equal(1, first.LongestStreak);
        Assert.Equal(day1, first.LastActivityLocalDate);
        Assert.Equal(0, first.StreakFreezes);

        // Second activity on the exact same local day must NOT increment streak
        var sameDay = StreakCalculator.Calculate(
            previousDate: first.LastActivityLocalDate,
            currentStreak: first.CurrentStreak,
            longestStreak: first.LongestStreak,
            currentFreezes: first.StreakFreezes,
            activityDate: day1,
            distinctActiveDaysInLast7Days: 1);

        Assert.Equal(1, sameDay.CurrentStreak);
        Assert.Equal(1, sameDay.LongestStreak);
        Assert.Equal(day1, sameDay.LastActivityLocalDate);
    }

    [Fact]
    public void Calculate_AdjacentDaysIncrementAndEarnsFreezeAtFiveActiveDaysCappedAtMax()
    {
        var day4 = new DateOnly(2026, 5, 13);
        var day5 = new DateOnly(2026, 5, 14);

        var fifthDay = StreakCalculator.Calculate(
            previousDate: day4,
            currentStreak: 4,
            longestStreak: 4,
            currentFreezes: 0,
            activityDate: day5,
            distinctActiveDaysInLast7Days: ContentLimits.WeeklyDaysForFreezeReward);

        Assert.Equal(5, fifthDay.CurrentStreak);
        Assert.Equal(5, fifthDay.LongestStreak);
        Assert.Equal(1, fifthDay.StreakFreezes);

        // Already at MaxStreakFreezes -> must stay capped at 2
        var capped = StreakCalculator.Calculate(
            previousDate: day5,
            currentStreak: 5,
            longestStreak: 5,
            currentFreezes: ContentLimits.MaxStreakFreezes,
            activityDate: day5.AddDays(1),
            distinctActiveDaysInLast7Days: 6);

        Assert.Equal(6, capped.CurrentStreak);
        Assert.Equal(ContentLimits.MaxStreakFreezes, capped.StreakFreezes);
    }

    [Fact]
    public void Calculate_BridgesSingleMissedDayWhenFreezeAvailableAndResetsOtherwise()
    {
        var day1 = new DateOnly(2026, 5, 10);
        var day3 = new DateOnly(2026, 5, 12); // missed May 11 (delta = 2)

        // With 1 freeze banked: streak continues and freeze is consumed
        var bridged = StreakCalculator.Calculate(
            previousDate: day1,
            currentStreak: 5,
            longestStreak: 5,
            currentFreezes: 1,
            activityDate: day3,
            distinctActiveDaysInLast7Days: 3);

        Assert.Equal(6, bridged.CurrentStreak);
        Assert.Equal(6, bridged.LongestStreak);
        Assert.Equal(0, bridged.StreakFreezes);
        Assert.Equal(day3, bridged.LastActivityLocalDate);

        // Without freeze: streak resets to 1, longestStreak is preserved
        var broken = StreakCalculator.Calculate(
            previousDate: day1,
            currentStreak: 5,
            longestStreak: 8,
            currentFreezes: 0,
            activityDate: day3,
            distinctActiveDaysInLast7Days: 2);

        Assert.Equal(1, broken.CurrentStreak);
        Assert.Equal(8, broken.LongestStreak);
        Assert.Equal(0, broken.StreakFreezes);
    }

    [Fact]
    public void ComputeEffectiveStreak_ReturnsZeroWhenStaleAndPreservesWhenCoveredByFreeze()
    {
        var today = new DateOnly(2026, 5, 15);

        Assert.Equal(4, StreakCalculator.ComputeEffectiveStreak(today, 4, 0, today));
        Assert.Equal(4, StreakCalculator.ComputeEffectiveStreak(today.AddDays(-1), 4, 0, today));
        Assert.Equal(4, StreakCalculator.ComputeEffectiveStreak(today.AddDays(-2), 4, 1, today));
        Assert.Equal(0, StreakCalculator.ComputeEffectiveStreak(today.AddDays(-2), 4, 0, today));
        Assert.Equal(0, StreakCalculator.ComputeEffectiveStreak(today.AddDays(-3), 4, 2, today));
    }
}
