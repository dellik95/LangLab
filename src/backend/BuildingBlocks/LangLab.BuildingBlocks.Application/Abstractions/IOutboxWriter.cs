using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IOutboxWriter
{
    Task EnqueueAsync(IIntegrationEvent integrationEvent, string? dedupeKey = null, CancellationToken cancellationToken = default);
}
