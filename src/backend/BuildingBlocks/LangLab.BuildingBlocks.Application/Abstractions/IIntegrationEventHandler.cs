using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken = default);
}
