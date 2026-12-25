using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IPaymentStore : IBillingAccountReader, IInvoiceReader, ICheckoutLinkStore
{
    Task<BillingCustomer?> FindCustomerByExternalIdAsync(string externalCustomerId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByExternalIdAsync(string provider, string externalSubscriptionId, CancellationToken cancellationToken = default);
    Task StagePlanChangeAsync(Guid subscriptionId, Guid messageId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<Subscription?> FindSubscriptionByIdAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
    Task<string> NextInvoiceNumberAsync(int year, CancellationToken cancellationToken = default);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default);
    Task<Invoice?> FindOriginalInvoiceAsync(string[] paymentReferences, CancellationToken cancellationToken = default);
    Task<BillingWebhookEvent?> FindWebhookEventAsync(string provider, string externalEventId, CancellationToken cancellationToken = default);
    Task AddWebhookEventAsync(BillingWebhookEvent webhookEvent, CancellationToken cancellationToken = default);
    Task<bool> TrySaveSettlementAsync(CancellationToken cancellationToken = default);
}
