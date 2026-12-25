using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface ICheckoutLinkStore
{
    Task<CheckoutIntent?> FindCheckoutByIdAsync(Guid intentId, CancellationToken ct);
    Task AddWithdrawalConsentAsync(WithdrawalConsent consent, CancellationToken cancellationToken = default);
}
