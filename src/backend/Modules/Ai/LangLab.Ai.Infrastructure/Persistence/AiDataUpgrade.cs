using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade run by the migrator while application replicas are offline.</summary>
public static class AiDataUpgrade
{
    public static async Task ApplyAsync(AiDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE reply SET [ReplyToMessageId] = question.[Id]
            FROM [ai].[AiMessages] AS reply
            JOIN [ai].[AiMessages] AS question ON question.[ConversationId] = reply.[ConversationId]
                AND question.[Sequence] = reply.[Sequence] - 1 AND question.[TraceId] = reply.[TraceId]
            WHERE reply.[ReplyToMessageId] IS NULL AND reply.[Role] = 'Assistant' AND reply.[State] = 'Completed'
                AND question.[Role] = 'User' AND question.[State] = 'Completed' AND LEN(reply.[TraceId]) > 0
                AND NOT EXISTS (SELECT 1 FROM [ai].[AiMessages] AS linked WHERE linked.[ReplyToMessageId] = question.[Id])
                AND NOT EXISTS (SELECT 1 FROM [ai].[AiMessages] AS other WHERE other.[ConversationId] = reply.[ConversationId]
                    AND other.[TraceId] = reply.[TraceId] AND other.[Id] NOT IN (reply.[Id], question.[Id]));
            """, ct);
    }
}
