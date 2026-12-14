using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Enums;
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

        if (subscription is not { Provider: BillingProviders.Development })
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.ProviderConfirmationRequired,
                "Issue the refund at the payment provider. The signed webhook confirms the adjustment.");

        var creditNote = await settlement.StageRefundAsync(invoice, subscription, invoice.TotalCents, cancellationToken);
        var messageId = Guid.CreateVersion7();
        if (!await settlement.CommitAsync(subscription?.Id, messageId, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(BillingErrorCodes.InvoiceAlreadyRefunded, "Invoice or subscription changed. Review before retrying.");
        }

        if (subscription is not null)
        {
            await settlement.DeliverAsync(messageId, cancellationToken);
        }

        return MapInvoice(creditNote);
    }
}
