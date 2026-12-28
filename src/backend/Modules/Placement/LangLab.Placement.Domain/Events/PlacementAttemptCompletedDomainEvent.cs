using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Placement.Domain.Events;

public sealed record PlacementAttemptCompletedDomainEvent(
    Guid EventId,
    Guid AttemptId,
    Guid UserId,
    string TargetLanguage,
    string RecommendedLevel,
    int ScorePercent,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;
