using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface ICheckoutStore : IBillingAccountReader
{
    Task AddCustomerAsync(BillingCustomer customer, CancellationToken cancellationToken = default);
    Task AddSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken = default);
    Task AddWithdrawalConsentAsync(WithdrawalConsent consent, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
