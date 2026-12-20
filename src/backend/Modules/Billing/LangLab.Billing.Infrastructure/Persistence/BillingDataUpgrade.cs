using LangLab.Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Billing.Infrastructure.Persistence;

/// <summary>Idempotent data upgrade run by the migrator while application replicas are offline.</summary>
public static class BillingDataUpgrade
{
    public static async Task ApplyAsync(BillingDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE [billing].[Customers]
            SET [ExternalCustomerId] = CONCAT('pending_', LOWER(REPLACE(CONVERT(varchar(36), [UserId]), '-', '')))
            WHERE [Provider] = 'stripe' AND [IsAnonymized] = 0
                AND [ExternalCustomerId] COLLATE Latin1_General_100_BIN2 =
                    CONCAT('cus_', LEFT(LOWER(REPLACE(CONVERT(varchar(36), [UserId]), '-', '')), 16));

            UPDATE [billing].[Subscriptions] SET [PlanCode] = 'pro' WHERE [PlanCode] = 'premium';
            UPDATE [billing].[OutboxMessages] SET [PayloadJson] = JSON_MODIFY([PayloadJson], '$.PlanCode', 'pro')
            WHERE [ProcessedAtUtc] IS NULL AND [Type] = 'billing.plan-changed.v1'
                AND JSON_VALUE(CASE WHEN ISJSON([PayloadJson]) = 1 THEN [PayloadJson] END, '$.PlanCode') = 'premium';
            """, ct);

        var pending = await db.WebhookEvents
            .Where(e => e.Status == BillingWebhookEvent.PendingPlanSync && !db.OutboxMessages.Any(m => m.Id == e.Id))
            .OrderBy(e => e.ProcessedAtUtc).ThenBy(e => e.Id).ToListAsync(ct);
        var repository = new EfBillingRepository(db);
        foreach (var receipt in pending)
        {
            var subscription = receipt.PendingPlanSubscriptionId is { } id
                ? await repository.FindSubscriptionByIdAsync(id, ct) : null;
            if (subscription is null || subscription.Provider != receipt.Provider)
            {
                receipt.RequireReconciliation();
                receipt.FlagForReview();
            }
            else
            {
                await repository.StagePlanChangeAsync(subscription.Id, receipt.Id, DateTimeOffset.UtcNow, ct);
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
