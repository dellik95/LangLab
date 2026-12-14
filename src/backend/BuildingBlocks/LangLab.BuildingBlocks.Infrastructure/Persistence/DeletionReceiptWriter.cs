using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public static class DeletionReceiptWriter
{
    // One scoped context per module. The receipt and any coverage marker commit with the deletion.
    public static async Task<DeletionReceipt> SaveDeletionAsync(this DbContext db,
        DeletionReceipt proposed, CancellationToken ct, string? coverage = null)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return proposed;
        }
        catch (DbUpdateException)
        {
            // A competing recovery may have deleted the same rows or inserted the receipt first.
            // A legacy receipt alone cannot confirm completion of a newer cleanup.
            db.ChangeTracker.Clear();
            var committed = await db.Set<DeletionReceipt>().AsNoTracking()
                .SingleOrDefaultAsync(r => r.Id == proposed.Id, ct);
            if (committed is null || coverage is not null && !await db.Set<ProcessedMessage>().AnyAsync(
                    m => m.MessageId == proposed.Id && m.HandlerName == coverage, ct))
                throw;
            return committed;
        }
    }
}
