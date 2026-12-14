using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class GenerationWork
{
    // All database operations finish before any remote provider is called.
    public static async Task<GenerationTicket?> TryStartAsync(DbContext db, string digest,
        DateTimeOffset now, TimeSpan lifetime, Func<DbUpdateException, bool> duplicate, CancellationToken ct)
    {
        var pending = db.Set<PendingGeneration>();
        var current = await pending.AsNoTracking().SingleOrDefaultAsync(x => x.Digest == digest, ct);
        if (current?.ExpiresAtUtc > now) return null;

        var ticket = new GenerationTicket(digest, Guid.CreateVersion7());
        if (current is null)
        {
            current = PendingGeneration.From(ticket, now + lifetime);
            pending.Add(current);
        }
        else
        {
            pending.Attach(current);
            current.Restart(ticket.AttemptId, now + lifetime);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return ticket;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || duplicate(ex))
        {
            return null;
        }
        finally
        {
            db.Entry(current).State = EntityState.Detached;
        }
    }

    // Stage alongside the generated result. A superseded attempt affects zero rows, rolling back both writes.
    public static async Task<bool> TryPublishAsync(DbContext db, GenerationTicket ticket, CancellationToken ct)
    {
        var completion = db.Remove(PendingGeneration.From(ticket));
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(e => e.Entity is PendingGeneration))
        {
            return false;
        }
        finally
        {
            completion.State = EntityState.Detached;
        }
    }

    public static async Task AbandonAsync(DbContext db, GenerationTicket ticket)
    {
        var row = db.Set<PendingGeneration>().Where(x => x.Digest == ticket.Digest && x.AttemptId == ticket.AttemptId);
        if (db.Database.IsRelational())
        {
            await row.ExecuteDeleteAsync(CancellationToken.None);
            return;
        }

        if (await row.AsNoTracking().AnyAsync())
            await TryPublishAsync(db, ticket, CancellationToken.None);
    }

    public static async Task<int> PurgeExpiredAsync(DbContext db, DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        if (batchSize <= 0) return 0;
        var rows = db.Set<PendingGeneration>().Where(x => x.ExpiresAtUtc <= now)
            .OrderBy(x => x.ExpiresAtUtc).ThenBy(x => x.Digest).Take(batchSize);
        if (db.Database.IsRelational()) return await rows.ExecuteDeleteAsync(ct);

        var expired = await rows.ToListAsync(ct);
        db.RemoveRange(expired);
        if (expired.Count != 0) await db.SaveChangesAsync(ct);
        return expired.Count;
    }
}
