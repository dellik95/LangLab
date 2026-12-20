using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiOperations(AiDbContext db, AiProviderRegistration registration, IOptions<TranslationOptions> config) : IAiOperations
{
    public Task<int> CountActiveKnowledgeChunksAsync(CancellationToken ct) => db.KnowledgeChunks.CountAsync(c => c.IsActive, ct);

    public async Task<List<TranslationProviderStatus>> GetProviderStatusesAsync(CancellationToken ct)
    {
        var statuses = await db.Set<TranslationProviderSettings>().Select(p => new
        {
            p.Name,
            p.Enabled,
            LastStatus = db.Set<TranslationAttempt>().Where(a => a.Provider == p.Name)
                .OrderByDescending(a => a.StartedAtUtc).Select(a => a.Status).FirstOrDefault()
        }).ToListAsync(ct);
        return statuses.Select(p => new TranslationProviderStatus(
            p.Name, p.Enabled, registration.IsTranslationConfigured(p.Name, config.Value), p.LastStatus)).ToList();
    }
}
