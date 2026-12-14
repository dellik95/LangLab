using LangLab.Billing.Domain.Entities;

namespace LangLab.Billing.Application;

public interface IInvoiceReader
{
    Task<IReadOnlyList<Invoice>> GetInvoicesForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Invoice?> FindInvoiceByIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
}
