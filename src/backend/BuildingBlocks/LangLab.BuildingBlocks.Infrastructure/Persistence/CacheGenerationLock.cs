using Microsoft.EntityFrameworkCore;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class CacheGenerationLock
{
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

    public static async Task<IAsyncDisposable> AcquireAsync(DbContext db, string resource, CancellationToken ct)
    {
        if (db.Database.ProviderName != "Microsoft.EntityFrameworkCore.SqlServer")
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
                $"DECLARE @status int; EXEC @status = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=-1; IF @status < 0 THROW 51000, 'Cache lock unavailable', 1;", ct);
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
