using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IBillingRepository
{
    Task<IReadOnlyList<BillingPlan>> GetActivePlansAsync(CancellationToken cancellationToken = default);
    Task<BillingPlan?> FindPlanByCodeAsync(string planCode, CancellationToken cancellationToken = default);

    Task<BillingCustomer?> FindCustomerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<BillingCustomer?> FindCustomerByExternalIdAsync(string externalCustomerId, CancellationToken cancellationToken = default);
    Task AddCustomerAsync(BillingCustomer customer, CancellationToken cancellationToken = default);

    Task<Subscription?> FindLatestSubscriptionForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByCheckoutSessionIdAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByExternalIdAsync(string externalSubscriptionId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByIdAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
    Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken = default);

    Task AddWithdrawalConsentAsync(WithdrawalConsent consent, CancellationToken cancellationToken = default);

    Task<string> NextInvoiceNumberAsync(int year, CancellationToken cancellationToken = default);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Invoice>> GetInvoicesForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Invoice?> FindInvoiceByIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<Invoice?> FindInvoiceByExternalPaymentIdAsync(string externalPaymentId, CancellationToken cancellationToken = default);

    Task<bool> WebhookEventExistsAsync(string provider, string externalEventId, CancellationToken cancellationToken = default);
    Task AddWebhookEventAsync(BillingWebhookEvent webhookEvent, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Subscription>> GetRecentSubscriptionsAsync(int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Invoice>> GetRecentInvoicesAsync(int limit, CancellationToken cancellationToken = default);
    Task<int> CountActiveSubscriptionsAsync(CancellationToken cancellationToken = default);
    Task<long> SumPaidRevenueCentsAsync(CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
