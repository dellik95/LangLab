using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed record KnowledgeReport(IReadOnlyList<KnowledgeCoverage> Coverage, int Pending,
    TimeSpan? OldestPendingAge, int? MissingOrStaleVectors, int? ObsoleteVectors);

public sealed class KnowledgeDiagnostics(KnowledgeCatalogScan scan, IKnowledgeRepository repository,
    IClock clock, ILogger<KnowledgeDiagnostics> logger, IKnowledgeVectorIndex? vectors = null)
{
    public async Task<KnowledgeReport> ReadAsync(CancellationToken ct)
    {
        var result = await scan.ReadAsync(ct);
        var verified = vectors != null;
        int missing = 0, obsolete = 0, pending = 0;
        DateTimeOffset? oldest = null;
        Guid? after = null;
        while (true)
        {
            var page = await repository.ReadVectorPageAsync(after, KnowledgeVectorDelivery.PageSize, ct);
            if (page.Count == 0) break;
            foreach (var chunk in page.Where(c => !c.VectorSynced))
            {
                pending++;
                var since = chunk.VectorPendingSinceUtc ?? chunk.IndexedAtUtc;
                if (oldest == null || since < oldest) oldest = since;
            }
            if (verified && vectors != null)
            {
                try
                {
                    var drift = await vectors.FindDriftAsync(page, ct);
                    missing += drift.Count(c => c.IsActive);
                    obsolete += drift.Count(c => !c.IsActive);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    verified = false;
                    logger.LogWarning("Knowledge vector verification unavailable ({Type})", ex.GetType().Name);
                }
            }
            if (page.Count < KnowledgeVectorDelivery.PageSize) break;
            after = page[^1].Id;
        }
        return new(result.Coverage, pending, clock.UtcNow - oldest, verified ? missing : null, verified ? obsolete : null);
    }
}
