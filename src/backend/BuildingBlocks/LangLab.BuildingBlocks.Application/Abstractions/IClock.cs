using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
