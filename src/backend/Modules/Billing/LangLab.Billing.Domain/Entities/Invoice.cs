using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class Invoice : Entity<Guid>
{
    public string InvoiceNumber { get; private set; } = string.Empty;
    public InvoiceKind Kind { get; private set; } = InvoiceKind.Invoice;
    public Guid? RelatedInvoiceId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? SubscriptionId { get; private set; }
    public string PlanCode { get; private set; } = "premium";
    public string Currency { get; private set; } = "EUR";
    public int SubtotalCents { get; private set; }
    public decimal VatRatePercent { get; private set; }
    public int VatAmountCents { get; private set; }
    public int TotalCents { get; private set; }
    public string CountryCode { get; private set; } = "UA";
    public string CustomerName { get; private set; } = string.Empty;
    public string CustomerEmail { get; private set; } = string.Empty;
    public string? CustomerVatNumber { get; private set; }
    public InvoiceStatus Status { get; private set; } = InvoiceStatus.Paid;
    public bool IsPiiAnonymized { get; private set; }
    public string? ExternalPaymentId { get; private set; }
    public DateTimeOffset IssuedAtUtc { get; private set; }

    private Invoice() { }

    public static Invoice CreatePaidInvoice(
        string invoiceNumber,
        Guid userId,
        Guid? subscriptionId,
        string planCode,
        int subtotalCents,
        decimal vatRatePercent,
        int vatAmountCents,
        int totalCents,
        string countryCode,
        string customerName,
        string customerEmail,
        string? customerVatNumber,
        string? externalPaymentId,
        DateTimeOffset issuedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        InvoiceNumber = invoiceNumber,
        Kind = InvoiceKind.Invoice,
        UserId = userId,
        SubscriptionId = subscriptionId,
        PlanCode = planCode.Trim().ToLowerInvariant(),
        Currency = "EUR",
        SubtotalCents = subtotalCents,
        VatRatePercent = vatRatePercent,
        VatAmountCents = vatAmountCents,
        TotalCents = totalCents,
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant(),
        CustomerName = customerName.Trim(),
        CustomerEmail = customerEmail.Trim(),
        CustomerVatNumber = string.IsNullOrWhiteSpace(customerVatNumber) ? null : customerVatNumber.Trim().ToUpperInvariant(),
        Status = InvoiceStatus.Paid,
        IsPiiAnonymized = false,
        ExternalPaymentId = externalPaymentId,
        IssuedAtUtc = issuedAtUtc
    };

    public static Invoice CreateCreditNote(
        string creditNoteNumber,
        Invoice original,
        DateTimeOffset issuedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        InvoiceNumber = creditNoteNumber,
        Kind = InvoiceKind.CreditNote,
        RelatedInvoiceId = original.Id,
        UserId = original.UserId,
        SubscriptionId = original.SubscriptionId,
        PlanCode = original.PlanCode,
        Currency = original.Currency,
        SubtotalCents = -Math.Abs(original.SubtotalCents),
        VatRatePercent = original.VatRatePercent,
        VatAmountCents = -Math.Abs(original.VatAmountCents),
        TotalCents = -Math.Abs(original.TotalCents),
        CountryCode = original.CountryCode,
        CustomerName = original.CustomerName,
        CustomerEmail = original.CustomerEmail,
        CustomerVatNumber = original.CustomerVatNumber,
        Status = InvoiceStatus.Paid,
        IsPiiAnonymized = original.IsPiiAnonymized,
        ExternalPaymentId = original.ExternalPaymentId,
        IssuedAtUtc = issuedAtUtc
    };

    public bool MatchesFullRefund(int refundedCents, string? currency) =>
        Kind == InvoiceKind.Invoice && refundedCents > 0 && refundedCents == TotalCents
        && string.Equals(Currency, currency, StringComparison.OrdinalIgnoreCase);

    public void MarkRefunded()
    {
        if (Kind != InvoiceKind.Invoice || Status != InvoiceStatus.Paid)
        {
            throw new InvalidOperationException("Only a paid invoice can be refunded.");
        }

        Status = InvoiceStatus.Refunded;
    }

    // EU 10-year tax retention: anonymize PII while strictly preserving invoice number, VAT, country, totals & date (#120)
    public void AnonymizePii()
    {
        CustomerName = "GDPR Anonymized Customer";
        CustomerEmail = "anonymized@gdpr.local";
        CustomerVatNumber = null;
        IsPiiAnonymized = true;
    }
}
