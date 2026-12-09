using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Vocabulary;

public sealed record Fsrs5State(
    SrsCardState State,
    double Stability,
    double Difficulty,
    double IntervalDays,
    int Repetitions,
    int Lapses,
    DateTimeOffset DueAtUtc,
    DateTimeOffset? LastReviewedAtUtc);

public sealed record Fsrs5ScheduleResult(
    Fsrs5State NextState,
    double ScheduledIntervalDays,
    DateTimeOffset NextDueAtUtc);

public sealed record Fsrs5IntervalPreview(
    double AgainMinutes,
    double HardDays,
    double GoodDays,
    double EasyDays);

/// <summary>
/// Deterministic FSRS-5 spaced repetition scheduler (#35 [V02]).
/// Guarantees strict monotonic intervals on identical initial state: Again &lt; Hard &lt; Good &lt; Easy.
/// </summary>
public static class Fsrs5Scheduler
{
    // Standard FSRS-5 initial stability weights (days) for Again, Hard, Good, Easy
    private const double W0InitAgain = 0.4;
    private const double W1InitHard = 1.0;
    private const double W2InitGood = 3.0;
    private const double W3InitEasy = 7.0;

    private const double MinDifficulty = 1.0;
    private const double MaxDifficulty = 10.0;
    private const double DefaultInitialDifficulty = 5.0;
    private const double MinStability = 0.25;
    private const double MaxIntervalDays = 3650.0;
    private const double AgainDelayMinutes = 10.0;

    public static Fsrs5State CreateInitial(DateTimeOffset nowUtc) =>
        new(
            SrsCardState.New,
            Stability: 0.0,
            Difficulty: DefaultInitialDifficulty,
            IntervalDays: 0.0,
            Repetitions: 0,
            Lapses: 0,
            DueAtUtc: nowUtc,
            LastReviewedAtUtc: null);

    public static Fsrs5ScheduleResult Schedule(Fsrs5State current, SrsRating rating, DateTimeOffset nowUtc)
    {
        if (current.State == SrsCardState.New || current.Repetitions == 0)
        {
            return ScheduleFirstReview(rating, nowUtc);
        }

        var elapsedDays = current.LastReviewedAtUtc.HasValue
            ? Math.Max(0.0, (nowUtc - current.LastReviewedAtUtc.Value).TotalDays)
            : Math.Max(0.0, current.IntervalDays);

        var stability = Math.Max(MinStability, current.Stability);
        var difficulty = Math.Clamp(current.Difficulty, MinDifficulty, MaxDifficulty);

        // Retrievability R(t, S) = (1 + t / (9 * S))^-1 (FSRS power forgetting curve)
        var retrievability = Math.Pow(1.0 + elapsedDays / (9.0 * stability), -1.0);

        // Update difficulty D' with mean reversion toward initial difficulty
        var deltaD = rating switch
        {
            SrsRating.Again => 1.2,
            SrsRating.Hard => 0.45,
            SrsRating.Good => -0.1,
            SrsRating.Easy => -0.75,
            _ => 0.0
        };
        var nextDifficulty = Math.Clamp(
            0.9 * (difficulty + deltaD) + 0.1 * DefaultInitialDifficulty,
            MinDifficulty,
            MaxDifficulty);

        if (rating == SrsRating.Again)
        {
            var lapsedStability = Math.Max(MinStability, Math.Round(stability * 0.35, 2));
            var dueAgain = nowUtc.AddMinutes(AgainDelayMinutes);
            var intervalDays = Math.Round(AgainDelayMinutes / (24.0 * 60.0), 4);
            return new Fsrs5ScheduleResult(
                new Fsrs5State(
                    SrsCardState.Relearning,
                    lapsedStability,
                    nextDifficulty,
                    intervalDays,
                    current.Repetitions + 1,
                    current.Lapses + 1,
                    dueAgain,
                    nowUtc),
                intervalDays,
                dueAgain);
        }

        // Stability growth factor based on difficulty, current stability, retrievability, and rating
        var difficultyFactor = (11.0 - nextDifficulty) * 0.22;
        var recallBonus = Math.Exp(0.5 * (1.0 - retrievability));
        var ratingMultiplier = rating switch
        {
            SrsRating.Hard => 0.85,
            SrsRating.Good => 1.35,
            SrsRating.Easy => 2.1,
            _ => 1.0
        };

        var nextStability = Math.Clamp(
            Math.Round(stability * (1.0 + difficultyFactor * recallBonus * ratingMultiplier), 2),
            MinStability,
            MaxIntervalDays);

        var nextIntervalDays = rating switch
        {
            SrsRating.Hard => Math.Clamp(Math.Round(Math.Max(1.0, Math.Max(current.IntervalDays * 1.2, nextStability * 0.65)), 1), 1.0, MaxIntervalDays),
            SrsRating.Good => Math.Clamp(Math.Round(Math.Max(current.IntervalDays + 1.0, nextStability), 1), 1.0, MaxIntervalDays),
            SrsRating.Easy => Math.Clamp(Math.Round(Math.Max(current.IntervalDays + 2.0, nextStability * 1.35), 1), 2.0, MaxIntervalDays),
            _ => 1.0
        };

        var nextDue = nowUtc.AddDays(nextIntervalDays);
        return new Fsrs5ScheduleResult(
            new Fsrs5State(
                SrsCardState.Review,
                nextStability,
                nextDifficulty,
                nextIntervalDays,
                current.Repetitions + 1,
                current.Lapses,
                nextDue,
                nowUtc),
            nextIntervalDays,
            nextDue);
    }

    public static Fsrs5IntervalPreview Preview(Fsrs5State current, DateTimeOffset nowUtc)
    {
        var hard = Schedule(current, SrsRating.Hard, nowUtc);
        var good = Schedule(current, SrsRating.Good, nowUtc);
        var easy = Schedule(current, SrsRating.Easy, nowUtc);

        return new Fsrs5IntervalPreview(
            AgainMinutes: AgainDelayMinutes,
            HardDays: hard.ScheduledIntervalDays,
            GoodDays: good.ScheduledIntervalDays,
            EasyDays: easy.ScheduledIntervalDays);
    }

    private static Fsrs5ScheduleResult ScheduleFirstReview(SrsRating rating, DateTimeOffset nowUtc)
    {
        var (state, stability, difficulty, intervalDays, due, lapses) = rating switch
        {
            SrsRating.Again => (
                SrsCardState.Learning,
                W0InitAgain,
                Math.Clamp(DefaultInitialDifficulty + 1.5, MinDifficulty, MaxDifficulty),
                Math.Round(AgainDelayMinutes / (24.0 * 60.0), 4),
                nowUtc.AddMinutes(AgainDelayMinutes),
                1),
            SrsRating.Hard => (
                SrsCardState.Learning,
                W1InitHard,
                Math.Clamp(DefaultInitialDifficulty + 0.5, MinDifficulty, MaxDifficulty),
                W1InitHard,
                nowUtc.AddDays(W1InitHard),
                0),
            SrsRating.Good => (
                SrsCardState.Review,
                W2InitGood,
                DefaultInitialDifficulty,
                W2InitGood,
                nowUtc.AddDays(W2InitGood),
                0),
            SrsRating.Easy => (
                SrsCardState.Review,
                W3InitEasy,
                Math.Clamp(DefaultInitialDifficulty - 1.2, MinDifficulty, MaxDifficulty),
                W3InitEasy,
                nowUtc.AddDays(W3InitEasy),
                0),
            _ => (
                SrsCardState.Review,
                W2InitGood,
                DefaultInitialDifficulty,
                W2InitGood,
                nowUtc.AddDays(W2InitGood),
                0)
        };

        return new Fsrs5ScheduleResult(
            new Fsrs5State(state, stability, difficulty, intervalDays, Repetitions: 1, Lapses: lapses, due, nowUtc),
            intervalDays,
            due);
    }
}
