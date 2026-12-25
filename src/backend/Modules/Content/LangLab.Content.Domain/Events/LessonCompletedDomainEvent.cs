using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Content.Domain.Events;

public sealed record LessonCompletedDomainEvent(
    Guid EventId,
    Guid UserId,
    Guid LessonId,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;
