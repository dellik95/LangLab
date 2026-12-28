using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Placement.Contracts.Events;

public sealed record PlacementCompletedIntegrationEvent(
    Guid EventId,
    Guid AttemptId,
    Guid UserId,
    string TargetLanguage,
    string RecommendedLevel,
    int ScorePercent,
    DateTimeOffset OccurredAtUtc) : IIntegrationEvent;
