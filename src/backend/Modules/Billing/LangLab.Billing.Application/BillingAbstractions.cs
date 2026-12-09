using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public sealed record PaymentGatewayCheckoutRequest(
    Guid UserId,
    string UserEmail,
    string CustomerName,
    string PlanCode,
    string PlanName,
    string BillingCycle,
    int TotalAmountCents,
    string Currency,
    string CountryCode,
    string SuccessUrl,
    string CancelUrl,
    string? StripePriceId);

public sealed record PaymentGatewayCheckoutResult(
    string Provider,
    string SessionId,
    string CheckoutUrl,
    bool IsDevMode);

public interface IPaymentGateway
{
    string ProviderName { get; }
    bool IsDevMode { get; }
    bool IsEnabled => true;

    Task<PaymentGatewayCheckoutResult> CreateCheckoutSessionAsync(
        PaymentGatewayCheckoutRequest request,
        CancellationToken cancellationToken = default);

    Task<string> CreateCustomerPortalUrlAsync(
        string externalCustomerId,
        string returnUrl,
        CancellationToken cancellationToken = default);

    bool VerifyWebhookSignature(string rawPayload, string? signatureHeader);
}

public interface IBillingRepository
{
    Task<IReadOnlyList<BillingPlan>> GetActivePlansAsync(CancellationToken cancellationToken = default);
    Task<BillingPlan?> FindPlanByCodeAsync(string planCode, CancellationToken cancellationToken = default);

    Task<BillingCustomer?> FindCustomerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddCustomerAsync(BillingCustomer customer, CancellationToken cancellationToken = default);

    Task<Subscription?> FindLatestSubscriptionForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByCheckoutSessionIdAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<Subscription?> FindSubscriptionByIdAsync(Guid subscriptionId, CancellationToken cancellationToken = default);
    Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken = default);

    Task AddWithdrawalConsentAsync(WithdrawalConsent consent, CancellationToken cancellationToken = default);

    Task<string> NextInvoiceNumberAsync(int year, CancellationToken cancellationToken = default);
    Task AddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Invoice>> GetInvoicesForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Invoice?> FindInvoiceByIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<bool> WebhookEventExistsAsync(string provider, string externalEventId, CancellationToken cancellationToken = default);
    Task AddWebhookEventAsync(BillingWebhookEvent webhookEvent, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Subscription>> GetRecentSubscriptionsAsync(int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Invoice>> GetRecentInvoicesAsync(int limit, CancellationToken cancellationToken = default);
    Task<int> CountActiveSubscriptionsAsync(CancellationToken cancellationToken = default);
    Task<long> SumPaidRevenueCentsAsync(CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
