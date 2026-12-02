namespace LangLab.BuildingBlocks.Domain.Primitives;

public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAtUtc { get; }
}

public interface IIntegrationEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAtUtc { get; }
}

public interface ISoftDeletable
{
    DateTimeOffset? DeletedAtUtc { get; }
    Guid? DeletedBy { get; }
    void MarkDeleted(DateTimeOffset deletedAtUtc, Guid? deletedBy);
}

public interface ILanguageScoped
{
    ValueObjects.LanguageCode TargetLanguage { get; }
}
