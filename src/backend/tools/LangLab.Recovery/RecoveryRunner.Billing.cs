using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private const string StripeSubscriptionPrefix = "sub_";

    private async Task<RecoveryResult> BillingAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        await using var billing = new BillingDbContext(Options<BillingDbContext>(BillingSchema.Name, BillingSchema.MigrationsHistoryTable));
        var user = await identity.Users.AsNoTracking().Where(u => u.Id == target.Id && u.Status != UserStatus.Deleted)
            .Select(u => new { u.PlanCode, u.BillingPlanRevision }).SingleOrDefaultAsync(ct);
        if (user is null || await identity.DataRequests.AnyAsync(r => r.OwnerId == target.Id && r.Type == DataRequestType.Delete, ct))
            return Review("Unavailable account or deletion in progress.");

        var now = time.GetUtcNow();
        var state = await billing.PlanStates.SingleOrDefaultAsync(s => s.UserId == target.Id, ct);
        if (user.BillingPlanRevision > (state?.Revision ?? 0)) return Review("Identity revision is ahead of Billing.");
        if (state is not null && await billing.OutboxMessages.AnyAsync(m => m.Id == state.LatestMessageId && m.ProcessedAtUtc == null, ct))
            return new(RecoveryStatus.PendingDelivery, new { state.LatestMessageId, state.Revision });

        var contracts = await billing.Subscriptions.Where(s => s.UserId == target.Id && s.CancellationRequestId == null)
            .OrderBy(s => s.Id).ToArrayAsync(ct);
        var active = contracts.Where(s => BillingPlanState.GrantsAccess(s.Status, s.GracePeriodEndUtc, now)).ToArray();
        if (active.Any(s => s.Provider != BillingProviders.Stripe || !PlanCodes.IsValid(s.PlanCode) ||
            s.CurrentPeriodStartUtc > now || (s.Status != SubscriptionStatus.PastDue && s.CurrentPeriodEndUtc <= now) ||
            !s.ExternalSubscriptionId.StartsWith(StripeSubscriptionPrefix, StringComparison.Ordinal) ||
            s.ExternalSubscriptionId.StartsWith("sub_pending", StringComparison.OrdinalIgnoreCase)))
            return Review("The source agreement needs provider verification.");
        var plan = BillingPlanState.EffectivePlan(active.Select(s => s.PlanCode));
        var agreements = active.Select(s => new
        {
            s.Id, s.PlanCode, s.Status, s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc, s.GracePeriodEndUtc, s.UpdatedAtUtc
        }).ToArray();
        var evidence = new { Current = user, ExpectedPlan = plan, Revision = state?.Revision ?? 0, Agreements = agreements };
        if (PlanCodes.IsValid(user.PlanCode) && PlanCodes.Normalize(user.PlanCode) == plan && user.BillingPlanRevision == evidence.Revision)
            return new(RecoveryStatus.NoChange, evidence);
        if (active.Length == 0)
            return Review("No verified active agreement. Do not remove historical or manual access automatically.");
        if (Preview(target, evidence, confirmation) is { } preview) return preview;

        // Only Billing writes. Its normal outbox, Inbox and entitlement invalidation complete the repair.
        var messageId = HashingHelpers.StableId($"billing:recovery:{confirmation}");
        var store = new EfBillingRepository(billing);
        await store.StagePlanChangeAsync(active[0].Id, messageId, now, ct);
        return await store.TrySaveSettlementAsync(ct)
            ? new(RecoveryStatus.PendingDelivery, new { MessageId = messageId, Plan = plan })
            : Stale();
    }
}
