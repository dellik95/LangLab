using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class UserBillingPlanSyncService(
    IdentityDbContext dbContext,
    IClock clock,
    IEntitlementChecker entitlementChecker) : IUserBillingPlanSync
{
    private const string Consumer = "identity.billing-plan.v1";

    public async Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default)
    {
        if (await AlreadyProcessedAsync(update.MessageId, cancellationToken))
        {
            // A previous attempt could have committed and then failed during invalidation.
            await entitlementChecker.InvalidateCacheAsync(update.UserId);
            return BillingPlanResult.AlreadyHandled;
        }

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == update.UserId, cancellationToken);
        if (user is null || user.Status == UserStatus.Deleted) return BillingPlanResult.UserUnavailable;

        var applied = user.TryApplyBillingPlan(update.Revision, update.PlanCode);
        dbContext.ProcessedMessages.Add(new ProcessedMessage
        {
            MessageId = update.MessageId,
            HandlerName = Consumer,
            ProcessedAtUtc = clock.UtcNow
        });

        try
        {
            // The inbox key and versioned user update commit or roll back together.
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();
            if (!await AlreadyProcessedAsync(update.MessageId, cancellationToken)) throw;
            await entitlementChecker.InvalidateCacheAsync(update.UserId);
            return BillingPlanResult.AlreadyHandled;
        }

        await entitlementChecker.InvalidateCacheAsync(update.UserId);
        return applied ? BillingPlanResult.Applied : BillingPlanResult.Superseded;
    }

    private Task<bool> AlreadyProcessedAsync(Guid id, CancellationToken ct) =>
        dbContext.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == Consumer, ct);
}
