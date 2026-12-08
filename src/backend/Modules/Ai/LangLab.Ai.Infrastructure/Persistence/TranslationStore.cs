using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class TranslationStore(AiDbContext db, IMemoryCache cache, IConfiguration config) : ITranslationStore
{
    // A small revision probe also enforces cross-instance invalidation and account erasure.
    public async Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct)
    {
        var cacheKey = $"translation:{owner:N}:{key}";
        if (cache.TryGetValue(cacheKey, out TranslationEntry? cached) && cached is not null &&
            await db.TranslationEntries.AnyAsync(x => x.Id == cached.Id && x.Revision == cached.Revision &&
                (x.UserId == owner || x.UserId == Guid.Empty), ct))
        {
            TranslationMetrics.Lookup("cache", cached);
            return cached;
        }
        var entry = await db.TranslationEntries.AsNoTracking().Where(x => x.IdentityKey == key && (x.UserId == owner || x.UserId == Guid.Empty))
            .OrderByDescending(x => x.UserId == owner).FirstOrDefaultAsync(ct);
        if (entry is not null)
        {
            Remember(owner, key, entry);
            TranslationMetrics.Lookup("database", entry);
        }
        return entry;
    }

    public void Remember(Guid owner, string key, TranslationEntry entry) =>
        cache.Set($"translation:{owner:N}:{key}", entry, TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Translation:CacheSeconds", 600), 1, 86400)));

    public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().AsNoTracking().ToListAsync(ct);

    private sealed class LocalGate
    {
        public SemaphoreSlim Semaphore { get; } = new(1);
        public int Users { get; set; }
    }

    private static readonly Dictionary<string, LocalGate> LocalGates = new();

    private static void LeaveGate(string resource, LocalGate gate)
    {
        lock (LocalGates)
        {
            if (--gate.Users == 0) LocalGates.Remove(resource);
        }
    }

    public async Task<IAsyncDisposable> LockAsync(Guid owner, string key, CancellationToken ct)
    {
        var resource = $"translation:{owner:N}:{key}";
        if (!db.Database.IsSqlServer())
        {
            LocalGate gate;
            lock (LocalGates)
            {
                if (!LocalGates.TryGetValue(resource, out gate!)) LocalGates.Add(resource, gate = new());
                gate.Users++;
            }
            try { await gate.Semaphore.WaitAsync(ct); }
            catch { LeaveGate(resource, gate); throw; }
            return new Lease(() =>
            {
                gate.Semaphore.Release();
                LeaveGate(resource, gate);
                return ValueTask.CompletedTask;
            });
        }

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlAsync(
                $"DECLARE @status int; EXEC @status = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=-1; IF @status < 0 THROW 51000, 'Translation lock unavailable', 1;", ct);
            return new Lease(async () =>
            {
                try
                {
                    await db.Database.ExecuteSqlAsync(
                        $"EXEC sys.sp_releaseapplock @Resource={resource}, @LockOwner='Session'");
                }
                finally { await db.Database.CloseConnectionAsync(); }
            });
        }
        catch
        {
            await db.Database.CloseConnectionAsync();
            throw;
        }
    }

    private sealed class Lease(Func<ValueTask> release) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => release();
    }
}
