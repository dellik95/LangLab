using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Invoices.AdminIssueRefund;

public sealed class AdminIssueRefundCommandHandler(
    IPaymentStore repository)
{
    public async Task<Outcome<InvoiceDto>> HandleAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await repository.FindInvoiceByIdAsync(invoiceId, cancellationToken);
        if (invoice is not { Kind: InvoiceKind.Invoice, Status: InvoiceStatus.Paid })
        {
            return (DomainFailure)new ConflictFailure(
                BillingErrorCodes.InvoiceAlreadyRefunded,
                "Invoice not found, already refunded, or is a credit note.");
        }

        var subscription = invoice.SubscriptionId is { } id
            ? await repository.FindSubscriptionByIdAsync(id, cancellationToken)
            : null;
        if (invoice.SubscriptionId.HasValue && subscription?.UserId != invoice.UserId)
        {
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.SubscriptionNotFound, "Invoice subscription could not be verified.");
        }

        return (DomainFailure)new ConflictFailure(BillingErrorCodes.ProviderConfirmationRequired,
            "Issue the refund at the payment provider. The signed webhook confirms the adjustment.");
    }
}
