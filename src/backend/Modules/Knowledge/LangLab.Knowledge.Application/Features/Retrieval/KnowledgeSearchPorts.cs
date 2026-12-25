using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Entities;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public interface IKnowledgeSearchReader
{
    Task<IReadOnlyList<KnowledgeSearchHitDto>> FullTextAsync(string query, string language, bool premium, int limit, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeSearchHitDto>> ResolveAsync(IReadOnlyList<Guid> rankedIds, string language, bool premium, int limit, CancellationToken ct);
}

public interface IKnowledgeVectorIndex
{
    Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct);
    Task EnsureAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct);
    Task RemoveAsync(IReadOnlyList<KnowledgeChunk> chunks, CancellationToken ct);
    Task<IReadOnlyList<Guid>> SearchAsync(string query, string language, bool premium, int limit, CancellationToken ct);
}
