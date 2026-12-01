using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class Fsrs5SchedulerTests
{
    [Fact]
    public void Schedule_OnIdenticalInitialState_AssignsStrictlyIncreasingIntervalsAcrossRatings()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var initial = Fsrs5Scheduler.CreateInitial(now);

        var again = Fsrs5Scheduler.Schedule(initial, SrsRating.Again, now);
        var hard = Fsrs5Scheduler.Schedule(initial, SrsRating.Hard, now);
        var good = Fsrs5Scheduler.Schedule(initial, SrsRating.Good, now);
        var easy = Fsrs5Scheduler.Schedule(initial, SrsRating.Easy, now);

        Assert.True(again.ScheduledIntervalDays < hard.ScheduledIntervalDays);
        Assert.True(hard.ScheduledIntervalDays < good.ScheduledIntervalDays);
        Assert.True(good.ScheduledIntervalDays < easy.ScheduledIntervalDays);

        Assert.True(easy.NextDueAtUtc > good.NextDueAtUtc);
        Assert.True(good.NextDueAtUtc > hard.NextDueAtUtc);
        Assert.True(hard.NextDueAtUtc > again.NextDueAtUtc);
        Assert.Equal(1, again.NextState.Lapses);
        Assert.Equal(0, easy.NextState.Lapses);
    }

    [Fact]
    public void Schedule_SubsequentReviewsGrowStabilityAndAgainTriggersRelearningLapse()
    {
        var day0 = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var initial = Fsrs5Scheduler.CreateInitial(day0);

        var firstGood = Fsrs5Scheduler.Schedule(initial, SrsRating.Good, day0);
        var day3 = firstGood.NextDueAtUtc;

        var secondHard = Fsrs5Scheduler.Schedule(firstGood.NextState, SrsRating.Hard, day3);
        var secondEasy = Fsrs5Scheduler.Schedule(firstGood.NextState, SrsRating.Easy, day3);
        Assert.True(secondEasy.ScheduledIntervalDays > secondHard.ScheduledIntervalDays);

        var lapsed = Fsrs5Scheduler.Schedule(secondEasy.NextState, SrsRating.Again, secondEasy.NextDueAtUtc);
        Assert.Equal(SrsCardState.Relearning, lapsed.NextState.State);
        Assert.Equal(1, lapsed.NextState.Lapses);
        Assert.True(lapsed.ScheduledIntervalDays < 1.0);
    }

    [Fact]
    public void Preview_ProducesMonotonicButtonLabels()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var preview = Fsrs5Scheduler.Preview(Fsrs5Scheduler.CreateInitial(now), now);

        Assert.True(preview.AgainMinutes > 0);
        Assert.True(preview.HardDays < preview.GoodDays);
        Assert.True(preview.GoodDays < preview.EasyDays);
    }
}
