using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Billing.Application.Payments;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Invoices;

public sealed class AdminIssueRefundCommandHandler(
    IBillingRepository repository,
    PaymentSettlement settlement)
{
    public async Task<Outcome<InvoiceDto>> HandleAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        var creditNote = await settlement.IssueRefundAsync(invoiceId, cancellationToken);
        if (creditNote is null)
        {
            return (DomainFailure)new ConflictFailure(
                BillingErrorCodes.InvoiceAlreadyRefunded,
                "Invoice not found, already refunded, or is a credit note.");
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapInvoice(creditNote);
    }
}
