using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Billing.Infrastructure.Retention;

public sealed class BillingDataRetentionHandler(BillingDbContext dbContext) : IDataRetentionHandler
{
    private const int MinBatchSize = 50;
    private const int MaxBatchSize = 2000;
    private const int ProcessedWebhookRetentionDays = 180;

    public string ModuleName => "Billing";

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        // Retain tax invoices for 10 years per EU VAT law; purge old webhook event logs > 180 days
        var webhookCutoff = nowUtc.AddDays(-ProcessedWebhookRetentionDays);
        var batchSize = Math.Clamp(policy.BatchSize, MinBatchSize, MaxBatchSize);
        var oldEvents = await dbContext.WebhookEvents
            .Where(w => w.Status == BillingWebhookEvent.Processed && w.ProcessedAtUtc < webhookCutoff)
            .OrderBy(w => w.ProcessedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        var expiredIntents = await dbContext.CheckoutIntents
            .Where(x => x.RetryUntilUtc <= nowUtc && (x.CheckoutUrl != null || x.MaskedIp != null))
            .OrderBy(x => x.RetryUntilUtc)
            .Take(batchSize).ToListAsync(cancellationToken);
        foreach (var intent in expiredIntents) intent.ForgetTransientData();

        if (oldEvents.Count > 0 || expiredIntents.Count > 0)
        {
            dbContext.WebhookEvents.RemoveRange(oldEvents);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new DataPurgeResult(ModuleName, oldEvents.Count, expiredIntents.Count);
    }

    public async Task<UserDataExportSection> ExportUserDataAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var customer = await dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        var subs = await dbContext.Subscriptions.AsNoTracking().Where(s => s.UserId == userId).ToListAsync(cancellationToken);
        var consents = await dbContext.WithdrawalConsents.AsNoTracking().Where(w => w.UserId == userId).ToListAsync(cancellationToken);
        var invoices = await dbContext.Invoices.AsNoTracking().Where(i => i.UserId == userId).ToListAsync(cancellationToken);

        return new UserDataExportSection(ModuleName, new
        {
            customer = customer is null ? null : new { customer.CountryCode, customer.VatNumber, customer.BillingName, customer.BillingEmail, customer.CreatedAtUtc },
            subscriptions = subs.Select(s => new { s.Id, s.PlanCode, BillingCycle = s.BillingCycle.ToString(), Status = s.Status.ToString(), s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc }),
            withdrawalConsents = consents.Select(w => new { w.CheckoutSessionId, w.CountryCode, w.VatRatePercent, w.WaiverTextVersion, w.AcceptedAtUtc }),
            invoices = invoices.Select(i => new { i.InvoiceNumber, Kind = i.Kind.ToString(), i.Currency, i.SubtotalCents, i.VatRatePercent, i.VatAmountCents, i.TotalCents, i.CountryCode, Status = i.Status.ToString(), i.IssuedAtUtc })
        });
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null)
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var anonymized = 0;

        var customer = await dbContext.Customers.FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
        if (customer is not null && !customer.IsAnonymized)
        {
            customer.AnonymizePii(nowUtc);
            anonymized++;
        }

        var intents = await dbContext.CheckoutIntents
            .Where(x => x.UserId == userId && (x.CheckoutUrl != null || x.MaskedIp != null))
            .ToListAsync(cancellationToken);
        foreach (var intent in intents)
        {
            intent.ForgetTransientData();
            anonymized++;
        }

        var activeSubs = await dbContext.Subscriptions
            .Where(s => s.UserId == userId)
            .ToListAsync(cancellationToken);
        foreach (var sub in activeSubs)
        {
            sub.RequestCancellationForDeletion(requestId, nowUtc);
        }

        // Preserve EU tax invoices for 10-year statutory retention while scrubbing personal data (#120)
        var invoices = await dbContext.Invoices
            .Where(i => i.UserId == userId && !i.IsPiiAnonymized)
            .ToListAsync(cancellationToken);
        foreach (var inv in invoices)
        {
            inv.AnonymizePii();
            anonymized++;
        }

        var updated = new DeletionReceipt(requestId, 0, anonymized);
        dbContext.Add(updated);
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
