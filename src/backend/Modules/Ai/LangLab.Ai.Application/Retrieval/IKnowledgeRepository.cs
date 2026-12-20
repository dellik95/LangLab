using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Retrieval;

public interface IKnowledgeRepository
{
    Task<IReadOnlyList<KnowledgeChunk>> GetPendingVectorsAsync(Guid? lessonId, Guid? after, int limit, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChunk>> GetDeliveredPageAsync(Guid? after, int limit, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChunk>> ReadActiveAsync(Guid[] lessons, CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChunk>> ReadVectorPageAsync(Guid? after, int limit, CancellationToken ct);
    Task<int> PendingVectorCountAsync(CancellationToken ct);
    Task<HashSet<Guid>> ActiveLessonIdsAsync(CancellationToken ct);
    Task<IReadOnlyList<KnowledgeChunk>> GetActiveChunksByLessonAsync(Guid lessonId, CancellationToken ct = default);
    Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default);
    Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default);
    Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
