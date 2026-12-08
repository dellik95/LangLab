using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Billing.Application.Payments;
using static LangLab.Billing.Application.BillingProjections;

namespace LangLab.Billing.Application.Invoices;

public sealed class InvoiceHandler(IBillingRepository repository, IInvoicePdfRenderer pdfRenderer, PaymentSettlement settlement)
{
    public async Task<IReadOnlyList<InvoiceDto>> GetMyInvoicesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var invoices = await repository.GetInvoicesForUserAsync(userId, cancellationToken);
        return invoices.Select(MapInvoice).ToArray();
    }

    public async Task<Outcome<(string FileName, byte[] PdfBytes)>> DownloadInvoicePdfAsync(
        Guid userId,
        Guid invoiceId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var invoice = await repository.FindInvoiceByIdAsync(invoiceId, cancellationToken);
        if (invoice is null || (!isAdmin && invoice.UserId != userId))
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.InvoiceNotFound, "Invoice not found.");
        }

        var bytes = pdfRenderer.Generate(invoice);
        return ($"{invoice.InvoiceNumber}.pdf", bytes);
    }

    public async Task<Outcome<InvoiceDto>> AdminIssueRefundAsync(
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
