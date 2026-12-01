using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsInRole(string role);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IOutboxWriter
{
    Task EnqueueAsync(IIntegrationEvent integrationEvent, string? dedupeKey = null, CancellationToken cancellationToken = default);
}

public interface ICommand<TResponse>;
public interface IQuery<TResponse>;

public interface ICacheableQuery<TResponse> : IQuery<TResponse>
{
    string CacheKey { get; }
    IReadOnlyCollection<string> Tags { get; }
    TimeSpan Expiration { get; }
}

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}

public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default);
}
