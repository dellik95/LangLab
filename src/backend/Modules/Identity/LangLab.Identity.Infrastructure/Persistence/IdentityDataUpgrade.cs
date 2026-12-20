using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade run by the migrator while application replicas are offline.</summary>
public static class IdentityDataUpgrade
{
    public static async Task ApplyAsync(IdentityDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE [identity].[Users] SET [PlanCode] = 'pro' WHERE [PlanCode] = 'premium';
            UPDATE [identity].[Users] SET [ManualPlanCode] = 'pro' WHERE [ManualPlanCode] = 'premium';
            """, ct);
    }
}
