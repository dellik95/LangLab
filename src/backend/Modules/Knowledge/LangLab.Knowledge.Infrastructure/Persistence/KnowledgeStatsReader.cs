using LangLab.Knowledge.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Knowledge.Infrastructure.Persistence;

public sealed class KnowledgeStatsReader(KnowledgeDbContext db) : IKnowledgeStatsReader
{
    public Task<int> CountActiveKnowledgeChunksAsync(CancellationToken ct = default) =>
        db.KnowledgeChunks.CountAsync(c => c.IsActive, ct);
}
