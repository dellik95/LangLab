using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface ICacheableQuery<TResponse> : IQuery<TResponse>
{
    string CacheKey { get; }
    IReadOnlyCollection<string> Tags { get; }
    TimeSpan Expiration { get; }
}
