namespace LangLab.BuildingBlocks.Domain.Primitives;

public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    IReadOnlyCollection<IIntegrationEvent> IntegrationEvents { get; }
    void ClearDomainEvents();
    void ClearIntegrationEvents();
}

public abstract class Entity<TId> : IHasDomainEvents, IEquatable<Entity<TId>>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];
    private readonly List<IIntegrationEvent> _integrationEvents = [];

    public TId Id { get; protected init; } = default!;

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    public IReadOnlyCollection<IIntegrationEvent> IntegrationEvents => _integrationEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    protected void RaiseIntegrationEvent(IIntegrationEvent integrationEvent) => _integrationEvents.Add(integrationEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
    public void ClearIntegrationEvents() => _integrationEvents.Clear();

    public bool Equals(Entity<TId>? other)
    {
        if (other is null || other.GetType() != GetType())
        {
            return false;
        }

        return EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    public override bool Equals(object? obj) => obj is Entity<TId> entity && Equals(entity);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        EqualityComparer<Entity<TId>>.Default.Equals(left, right);

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}

public interface IAuditableEntity
{
    DateTimeOffset CreatedAtUtc { get; }
    Guid? CreatedBy { get; }
    DateTimeOffset? UpdatedAtUtc { get; }
    Guid? UpdatedBy { get; }
    void SetCreatedAudit(DateTimeOffset timestampUtc, Guid? actorId);
    void SetUpdatedAudit(DateTimeOffset timestampUtc, Guid? actorId);
}

public abstract class AuditableEntity<TId> : Entity<TId>, IAuditableEntity
    where TId : notnull
{
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public Guid? UpdatedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public void SetCreatedAudit(DateTimeOffset timestampUtc, Guid? actorId)
    {
        CreatedAtUtc = timestampUtc;
        CreatedBy = actorId;
    }

    public void SetUpdatedAudit(DateTimeOffset timestampUtc, Guid? actorId)
    {
        UpdatedAtUtc = timestampUtc;
        UpdatedBy = actorId;
    }
}

public abstract class AuditableAggregateRoot<TId> : AuditableEntity<TId>
    where TId : notnull
{
}

public abstract record ValueObject;
