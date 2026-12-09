using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiOperations(AiDbContext db) : IAiOperations
{
    public Task<int> CountActiveKnowledgeChunksAsync(CancellationToken ct) => db.KnowledgeChunks.CountAsync(c => c.IsActive, ct);
    public Task<List<TranslationProviderStatus>> GetProviderStatusesAsync(CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().Select(p => new TranslationProviderStatus(p.Name, p.Enabled,
            db.Set<TranslationAttempt>().Where(a => a.Provider == p.Name).OrderByDescending(a => a.StartedAtUtc)
                .Select(a => a.Status).FirstOrDefault())).ToListAsync(ct);
}
