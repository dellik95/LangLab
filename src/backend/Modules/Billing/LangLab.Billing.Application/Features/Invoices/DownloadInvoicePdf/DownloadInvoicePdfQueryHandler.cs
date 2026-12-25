using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Invoices.DownloadInvoicePdf;

public sealed class DownloadInvoicePdfQueryHandler(
    IInvoiceReader repository,
    IInvoicePdfRenderer pdfRenderer)
{
    public async Task<Outcome<(string FileName, byte[] PdfBytes)>> HandleAsync(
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
}
