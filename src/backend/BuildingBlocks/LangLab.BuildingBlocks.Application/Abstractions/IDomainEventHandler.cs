using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}
