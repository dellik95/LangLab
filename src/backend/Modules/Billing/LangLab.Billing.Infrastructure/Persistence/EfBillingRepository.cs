using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using System.Data;
using LangLab.Billing.Application;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LangLab.Billing.Infrastructure.Persistence;

public sealed class EfBillingRepository(BillingDbContext dbContext) : IBillingRepository
{
    private const int AmbiguousMatchCount = 2;
    private static long _inMemorySeq;

    public async Task<IReadOnlyList<BillingPlan>> GetActivePlansAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Plans
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(cancellationToken);

    public Task<BillingPlan?> FindPlanByCodeAsync(string planCode, CancellationToken cancellationToken = default) =>
        dbContext.Plans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Code == planCode && p.IsActive, cancellationToken);

    public Task<BillingCustomer?> FindCustomerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Customers.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

    public Task<BillingCustomer?> FindCustomerByExternalIdAsync(string externalCustomerId, CancellationToken cancellationToken = default) =>
        dbContext.Customers.FirstOrDefaultAsync(c => c.ExternalCustomerId == externalCustomerId, cancellationToken);

    public Task AddCustomerAsync(BillingCustomer customer, CancellationToken cancellationToken = default)
    {
        dbContext.Customers.Add(customer);
        return Task.CompletedTask;
    }

    public Task<Subscription?> FindLatestSubscriptionForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Subscriptions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
            .ThenByDescending(s => s.Status == SubscriptionStatus.PastDue)
            .ThenByDescending(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && s.PlanCode == PlanCodes.Team)
            .ThenByDescending(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && s.PlanCode == PlanCodes.Ultra)
            .ThenByDescending(s => s.CreatedAtUtc)
            .ThenByDescending(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Subscription?> FindSubscriptionByCheckoutSessionIdAsync(string provider, string sessionId, CancellationToken cancellationToken = default)
    {
        var match = await dbContext.Subscriptions.SingleOrDefaultAsync(
            s => s.Provider == provider && s.CheckoutSessionId == sessionId, cancellationToken);
        return match?.CheckoutSessionId == sessionId ? match : null;
    }

    public async Task<Subscription?> FindSubscriptionByExternalIdAsync(string provider, string externalSubscriptionId, CancellationToken cancellationToken = default)
    {
        var match = await dbContext.Subscriptions.SingleOrDefaultAsync(
            s => s.Provider == provider && s.ExternalSubscriptionId == externalSubscriptionId, cancellationToken);
        return match?.ExternalSubscriptionId == externalSubscriptionId ? match : null;
    }

    public Task<bool> IsPlanSyncPendingAsync(Guid userId, CancellationToken cancellationToken) =>
        dbContext.PlanStates.AnyAsync(state => state.UserId == userId && dbContext.OutboxMessages
            .Any(m => m.Id == state.LatestMessageId && m.ProcessedAtUtc == null), cancellationToken);

    public async Task StagePlanChangeAsync(Guid subscriptionId, Guid messageId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var changed = await dbContext.Subscriptions.FindAsync([subscriptionId], cancellationToken)
            ?? throw new InvalidOperationException("Cannot publish an unlinked subscription.");

        // Read the version before the snapshot. Concurrent settlements for different
        // subscriptions of the same user must compete on one version at commit time.
        var state = await dbContext.PlanStates.FindAsync([changed.UserId], cancellationToken);
        if (state is null)
        {
            state = BillingPlanState.ForUser(changed.UserId);
            dbContext.PlanStates.Add(state);
        }

        var hasLocalChange = dbContext.Entry(changed).State is EntityState.Modified or EntityState.Added;
        var persisted = await dbContext.Subscriptions.AsNoTracking()
            .Where(s => s.UserId == changed.UserId && s.CancellationRequestId == null && (!hasLocalChange || s.Id != changed.Id)
                && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing || s.Status == SubscriptionStatus.PastDue))
            .Select(s => new { s.PlanCode, s.Status, s.GracePeriodEndUtc })
            .ToListAsync(cancellationToken);
        var plans = persisted.Where(s => BillingPlanState.GrantsAccess(s.Status, s.GracePeriodEndUtc, now))
            .Select(s => s.PlanCode).ToList();
        if (hasLocalChange && changed.CancellationRequestId == null && BillingPlanState.GrantsAccess(changed.Status, changed.GracePeriodEndUtc, now))
            plans.Add(changed.PlanCode);

        var plan = state.Advance(messageId, plans);
        var update = new BillingPlanUpdate(messageId, changed.UserId, subscriptionId, state.Revision, plan);
        dbContext.OutboxMessages.Add(BillingPlanMessages.Create(update, now));
    }

    public Task<Subscription?> FindSubscriptionByIdAsync(Guid subscriptionId, CancellationToken cancellationToken = default) =>
        dbContext.Subscriptions.FirstOrDefaultAsync(s => s.Id == subscriptionId, cancellationToken);

    public Task<CheckoutIntent?> FindCheckoutByIdAsync(Guid intentId, CancellationToken ct) =>
        dbContext.CheckoutIntents.Include(x => x.Subscription).SingleOrDefaultAsync(x => x.Id == intentId, ct);

    public Task<CheckoutIntent?> FindCheckoutAsync(Guid userId, string keyHash, CancellationToken ct) =>
        dbContext.CheckoutIntents.Include(x => x.Subscription)
            .SingleOrDefaultAsync(x => x.UserId == userId && x.KeyHash == keyHash, ct);

    public void AddCheckout(CheckoutIntent intent) => dbContext.CheckoutIntents.Add(intent);

    public Task<bool> TrySaveCheckoutAsync(CancellationToken ct) => TrySaveSettlementAsync(ct);

    public Task AddWithdrawalConsentAsync(WithdrawalConsent consent, CancellationToken cancellationToken = default)
    {
        dbContext.WithdrawalConsents.Add(consent);
        return Task.CompletedTask;
    }

    public async Task<string> NextInvoiceNumberAsync(int year, CancellationToken cancellationToken = default)
    {
        long nextVal;
        if (dbContext.Database.IsRelational())
        {
            var conn = dbContext.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
            {
                await conn.OpenAsync(cancellationToken);
            }

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandText = $"SELECT NEXT VALUE FOR [{BillingSchema.Name}].[{BillingSchema.InvoiceNumberSequence}]";
            var scalar = await cmd.ExecuteScalarAsync(cancellationToken);
            nextVal = Convert.ToInt64(scalar);
        }
        else
        {
            nextVal = Interlocked.Increment(ref _inMemorySeq);
        }

        return $"LL-{year:D4}-{nextVal:D6}";
    }

    public Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default)
    {
        dbContext.Invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Invoice>> GetInvoicesForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.UserId == userId)
            .OrderByDescending(i => i.IssuedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<Invoice?> FindInvoiceByIdAsync(Guid invoiceId, CancellationToken cancellationToken = default) =>
        dbContext.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, cancellationToken);

    public async Task<Invoice?> FindOriginalInvoiceAsync(string[] paymentReferences, CancellationToken cancellationToken = default)
    {
        // A credit note shares its payment reference with the invoice. Reject ambiguous legacy data
        // and compare IDs ordinally even under a case-insensitive SQL Server collation.
        var matches = await dbContext.Invoices
            .Where(i => i.Kind == InvoiceKind.Invoice && i.ExternalPaymentId != null && paymentReferences.Contains(i.ExternalPaymentId))
            .Take(AmbiguousMatchCount)
            .ToListAsync(cancellationToken);
        return matches is [var match] && paymentReferences.Contains(match.ExternalPaymentId, StringComparer.Ordinal) ? match : null;
    }

    public Task<BillingWebhookEvent?> FindWebhookEventAsync(string provider, string externalEventId, CancellationToken cancellationToken = default) =>
        dbContext.WebhookEvents.SingleOrDefaultAsync(e => e.Provider == provider && e.ExternalEventId == externalEventId, cancellationToken);

    public async Task<bool> TrySaveSettlementAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A competing delivery changed the invoice, subscription or receipt we read.
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number)
            && ex.Entries.Any(e => e.Entity is BillingWebhookEvent or Subscription or BillingPlanState or CheckoutIntent or BillingCustomer
                or LangLab.BuildingBlocks.Infrastructure.Outbox.OutboxMessage))
        {
            // A concurrent insert won a unique provider key. Re-read its committed result.
        }

        dbContext.ChangeTracker.Clear();
        return false;
    }

    public Task AddWebhookEventAsync(BillingWebhookEvent webhookEvent, CancellationToken cancellationToken = default)
    {
        dbContext.WebhookEvents.Add(webhookEvent);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<Subscription>> GetRecentSubscriptionsAsync(int limit, CancellationToken cancellationToken = default) =>
        await dbContext.Subscriptions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Invoice>> GetRecentInvoicesAsync(int limit, CancellationToken cancellationToken = default) =>
        await dbContext.Invoices
            .AsNoTracking()
            .OrderByDescending(i => i.IssuedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<int> CountActiveSubscriptionsAsync(CancellationToken cancellationToken = default) =>
        dbContext.Subscriptions
            .AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Active, cancellationToken);

    public async Task<long> SumPaidRevenueCentsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Kind == InvoiceKind.Invoice && i.Status == InvoiceStatus.Paid)
            .Select(i => (long)i.TotalCents)
            .SumAsync(cancellationToken);
}
