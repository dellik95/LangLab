using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public static partial class AiAgentSeeder
{
    public static async Task<int> SeedAsync(AiDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var defaults = BuildDefaults(DateTimeOffset.UtcNow);
        var keys = defaults.Select(a => a.AgentKey).ToArray();
        var versions = await dbContext.AgentVersions.Where(a => keys.Contains(a.AgentKey))
            .ToListAsync(cancellationToken);
        var byKey = versions.ToLookup(a => a.AgentKey, StringComparer.OrdinalIgnoreCase);
        var added = 0;
        foreach (var seed in defaults)
        {
            var history = byKey[seed.AgentKey].ToList();
            // Preserve a deliberate rollback, archive, custom admin publish, or an administrator's decision to disable an agent.
            if (history.Count > 0 && (
                history.Any(v => v.Version >= seed.Version || v.PublishedBy.HasValue || !v.IsEnabled)
                || !history.Any(v => v.IsActive)))
                continue;

            // Preserve the existing upgrade from the original translator to its newer built-in prompt.
            foreach (var previous in history)
                dbContext.Entry(previous).Property(v => v.IsActive).CurrentValue = false;

            dbContext.AgentVersions.Add(seed);
            added++;
        }

        if (added != 0) await dbContext.SaveChangesAsync(cancellationToken);
        return added;
    }
}
