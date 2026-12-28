using Microsoft.EntityFrameworkCore;

namespace LangLab.Placement.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade run by the migrator while application replicas are offline.</summary>
public static class PlacementDataUpgrade
{
    public static async Task ApplyAsync(PlacementDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE [placement].[PlacementAttempts]
            SET [BankVersion] = 1, [UsedAiEvaluation] = CASE WHEN [Status] = 'Completed' THEN [UsedAiEvaluation] ELSE 0 END
            WHERE [BankVersion] = 0 AND [TargetLanguage] = 'es' AND [TotalPlannedQuestions] = 18;

            UPDATE [placement].[PlacementAttempts] SET [Status] = 'Abandoned'
            WHERE [BankVersion] = 0 AND [Status] = 'InProgress';
            """, ct);
    }
}
