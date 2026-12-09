using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Invoices;

public sealed class GetMyInvoicesQueryHandler(IBillingRepository repository)
{
    public async Task<IReadOnlyList<InvoiceDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var invoices = await repository.GetInvoicesForUserAsync(userId, cancellationToken);
        return invoices.Select(MapInvoice).ToArray();
    }
}
