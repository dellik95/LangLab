using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade run by the migrator while application replicas are offline.</summary>
public static class ContentDataUpgrade
{
    public static async Task ApplyAsync(ContentDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE [content].[PlacementAttempts]
            SET [BankVersion] = 1, [UsedAiEvaluation] = CASE WHEN [Status] = 'Completed' THEN [UsedAiEvaluation] ELSE 0 END
            WHERE [BankVersion] = 0 AND [TargetLanguage] = 'es' AND [TotalPlannedQuestions] = 18;

            UPDATE [content].[PlacementAttempts] SET [Status] = 'Abandoned'
            WHERE [BankVersion] = 0 AND [Status] = 'InProgress';
            """, ct);
    }
}
