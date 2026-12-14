using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class WordReviewEvent : Entity<Guid>
{
    private WordReviewEvent() { }

    public Guid UserId { get; private set; }
    public Guid UserWordId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public SrsRating Rating { get; private set; }
    public string AlgorithmVersion { get; private set; } = VocabularyLimits.Fsrs5AlgorithmVersion;
    public DateTimeOffset PreviousDueAtUtc { get; private set; }
    public DateTimeOffset NextDueAtUtc { get; private set; }
    public double NewIntervalDays { get; private set; }
    public DateTimeOffset ReviewedAtUtc { get; private set; }
    public int? ExpectedVersion { get; private set; }
    public int? ResultVersion { get; private set; }
    public SrsCardState? NextState { get; private set; }

    public static WordReviewEvent Create(
        Guid userId,
        Guid userWordId,
        string requestId,
        SrsRating rating,
        DateTimeOffset previousDueAtUtc,
        DateTimeOffset nextDueAtUtc,
        double newIntervalDays,
        DateTimeOffset reviewedAtUtc,
        int? expectedVersion = null,
        int? resultVersion = null,
        SrsCardState? nextState = null) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        UserWordId = userWordId,
        RequestId = requestId.Trim(),
        Rating = rating,
        AlgorithmVersion = VocabularyLimits.Fsrs5AlgorithmVersion,
        PreviousDueAtUtc = previousDueAtUtc,
        NextDueAtUtc = nextDueAtUtc,
        NewIntervalDays = newIntervalDays,
        ReviewedAtUtc = reviewedAtUtc,
        ExpectedVersion = expectedVersion,
        ResultVersion = resultVersion,
        NextState = nextState
    };
}
