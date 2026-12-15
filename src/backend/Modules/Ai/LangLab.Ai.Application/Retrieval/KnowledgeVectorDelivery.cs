using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Retrieval;

public sealed class KnowledgeVectorDelivery(IKnowledgeRepository repository, IKnowledgeVectorIndex? vectorIndex = null)
{
    public const int PageSize = 64;

    public Task<int> PreviewAsync(CancellationToken ct) => repository.PendingVectorCountAsync(ct);

    public async Task<int> DeliverAsync(Guid? lessonId, CancellationToken ct)
    {
        if (vectorIndex == null) return 0;
        var count = 0;
        Guid? after = null;
        while (true)
        {
            var batch = await repository.GetPendingVectorsAsync(lessonId, after, PageSize, ct);
            if (batch.Count == 0) break;
            await ApplyAsync(batch, ct);
            count += batch.Count;
            after = batch[^1].Id;
            if (batch.Count < PageSize) break;
        }
        return count;
    }

    // Already acknowledged SQL rows can drift after the index is restored from backup.
    // The audit never changes SQL. Normal pending deliveries use a separate cursor.
    public async Task<(Guid? Next, int Differences)> ReconcilePageAsync(
        Guid? after, CancellationToken ct, bool repair = false)
    {
        if (vectorIndex == null) return (null, 0);
        var page = await repository.GetDeliveredPageAsync(after, PageSize, ct);
        var drift = await vectorIndex.FindDriftAsync(page, ct);
        if (repair && drift.Count > 0) await WriteVectorsAsync(drift, ct);
        return (page.Count < PageSize ? null : page[^1].Id, drift.Count);
    }

    public async Task ApplyAsync(IReadOnlyList<KnowledgeChunk> batch, CancellationToken ct)
    {
        if (vectorIndex == null) return;
        await WriteVectorsAsync(batch, ct);
        foreach (var chunk in batch) chunk.AcknowledgeVector();
        await repository.SaveChangesAsync(ct);
    }

    private async Task WriteVectorsAsync(IReadOnlyList<KnowledgeChunk> batch, CancellationToken ct)
    {
        if (vectorIndex == null) return;
        var removed = batch.Where(c => !c.IsActive).ToArray();
        var active = batch.Where(c => c.IsActive).ToArray();
        if (removed.Length > 0) await vectorIndex.RemoveAsync(removed, ct);
        if (active.Length > 0) await vectorIndex.EnsureAsync(active, ct);
    }
}
