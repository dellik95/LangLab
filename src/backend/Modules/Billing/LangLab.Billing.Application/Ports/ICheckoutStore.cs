using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface ICheckoutStore : IBillingAccountReader, ICheckoutLinkStore
{
    Task AddCustomerAsync(BillingCustomer customer, CancellationToken cancellationToken = default);
    Task<CheckoutIntent?> FindCheckoutAsync(Guid userId, string keyHash, CancellationToken ct);
    void AddCheckout(CheckoutIntent intent);
    Task<bool> TrySaveCheckoutAsync(CancellationToken ct);
}
