using LangLab.Billing.Contracts;
using Microsoft.EntityFrameworkCore;
using LangLab.Billing.Domain.Enums;
namespace LangLab.Billing.Infrastructure.Persistence;

public sealed class BillingAnalyticsReader(BillingDbContext billingDb) : IBillingAnalyticsReader
{
    public async Task<BillingAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, CancellationToken cancellationToken)
    {
        var activePaidSubscriptions = await billingDb.Subscriptions
            .AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Active, cancellationToken);

        var periodRevenueCents = await billingDb.Invoices
            .AsNoTracking()
            .Where(i => i.IssuedAtUtc >= currentStartOffset)
            .SumAsync(i => (long?)i.TotalCents, cancellationToken) ?? 0;

        var prevRevenueCents = await billingDb.Invoices
            .AsNoTracking()
            .Where(i => i.IssuedAtUtc >= prevStartOffset && i.IssuedAtUtc < currentStartOffset)
            .SumAsync(i => (long?)i.TotalCents, cancellationToken) ?? 0;

        return new(activePaidSubscriptions, periodRevenueCents, prevRevenueCents);
    }
}
