
namespace LangLab.Billing.Contracts;

public sealed record BillingAnalytics(int PaidSubscriptions, long Revenue, long PreviousRevenue);

public interface IBillingAnalyticsReader
{
    Task<BillingAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, CancellationToken cancellationToken);
}
