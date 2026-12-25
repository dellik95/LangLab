using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Translation.Domain.Events;

public sealed record TranslationRevisionChangedDomainEvent(
    Guid EventId,
    Guid EntryId,
    Guid Revision,
    bool IsManual,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;
