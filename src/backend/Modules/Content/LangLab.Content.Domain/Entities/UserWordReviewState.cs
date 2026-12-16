using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class UserWordReviewState
{
    private UserWordReviewState() { }

    public Guid UserWordId { get; private set; }
    public int Version { get; private set; }
    public string AlgorithmVersion { get; private set; } = VocabularyLimits.Fsrs5AlgorithmVersion;
    public SrsCardState State { get; private set; } = SrsCardState.New;
    public DateTimeOffset DueAtUtc { get; private set; }
    public double IntervalDays { get; private set; }
    public double Stability { get; private set; }
    public double Difficulty { get; private set; } = 5.0;
    public int Repetitions { get; private set; }
    public int Lapses { get; private set; }
    public DateTimeOffset? LastReviewedAtUtc { get; private set; }

    public static UserWordReviewState CreateInitial(Guid userWordId, DateTimeOffset nowUtc)
    {
        var init = Fsrs5Scheduler.CreateInitial(nowUtc);
        return new UserWordReviewState
        {
            UserWordId = userWordId,
            AlgorithmVersion = VocabularyLimits.Fsrs5AlgorithmVersion,
            State = init.State,
            DueAtUtc = init.DueAtUtc,
            IntervalDays = init.IntervalDays,
            Stability = init.Stability,
            Difficulty = init.Difficulty,
            Repetitions = init.Repetitions,
            Lapses = init.Lapses,
            LastReviewedAtUtc = init.LastReviewedAtUtc
        };
    }

    public Fsrs5State ToFsrs5State() =>
        new(State, Stability, Difficulty, IntervalDays, Repetitions, Lapses, DueAtUtc, LastReviewedAtUtc);

    public Fsrs5ScheduleResult ApplyRating(SrsRating rating, DateTimeOffset nowUtc)
    {
        var result = Fsrs5Scheduler.Schedule(ToFsrs5State(), rating, nowUtc);
        Version = checked(Version + 1);
        State = result.NextState.State;
        Stability = result.NextState.Stability;
        Difficulty = result.NextState.Difficulty;
        IntervalDays = result.NextState.IntervalDays;
        Repetitions = result.NextState.Repetitions;
        Lapses = result.NextState.Lapses;
        DueAtUtc = result.NextState.DueAtUtc;
        LastReviewedAtUtc = result.NextState.LastReviewedAtUtc;
        return result;
    }
}
