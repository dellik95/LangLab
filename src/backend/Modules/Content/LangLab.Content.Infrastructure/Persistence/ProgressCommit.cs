using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Persistence;

internal static class ProgressCommit
{
    // One SaveChanges per action. Re-read all inputs after a competing insert or version change.
    internal static async Task<bool> TrySaveProgressAsync(this ContentDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
