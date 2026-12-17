using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class Invoice : Entity<Guid>
{
    public const string BillingCurrency = "EUR";

    public string InvoiceNumber { get; private set; } = string.Empty;
    public InvoiceKind Kind { get; private set; } = InvoiceKind.Invoice;
    public Guid? RelatedInvoiceId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? SubscriptionId { get; private set; }
    public string PlanCode { get; private set; } = string.Empty;
    public string Currency { get; private set; } = BillingCurrency;
    public int SubtotalCents { get; private set; }
    public decimal VatRatePercent { get; private set; }
    public int VatAmountCents { get; private set; }
    public int RefundedCents { get; private set; }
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
        Currency = BillingCurrency,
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

    public Invoice ApplyRefund(string creditNoteNumber, int cumulativeCents, DateTimeOffset issuedAtUtc)
    {
        if (Kind != InvoiceKind.Invoice || Status != InvoiceStatus.Paid ||
            cumulativeCents <= RefundedCents || cumulativeCents > TotalCents)
            throw new InvalidOperationException("Invalid refund amount.");

        // Round the cumulative tax, then subtract the prior share so the final cents reconcile.
        int TaxAt(int gross) => (int)decimal.Round((decimal)VatAmountCents * gross / TotalCents,
            0, MidpointRounding.AwayFromZero);
        var delta = cumulativeCents - RefundedCents;
        var tax = TaxAt(cumulativeCents) - TaxAt(RefundedCents);
        RefundedCents = cumulativeCents;
        if (RefundedCents == TotalCents) Status = InvoiceStatus.Refunded;
        return new Invoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceNumber = creditNoteNumber,
            Kind = InvoiceKind.CreditNote,
            RelatedInvoiceId = this.Id,
            UserId = this.UserId,
            SubscriptionId = this.SubscriptionId,
            PlanCode = this.PlanCode,
            Currency = this.Currency,
            SubtotalCents = tax - delta,
            VatRatePercent = this.VatRatePercent,
            VatAmountCents = -tax,
            TotalCents = -delta,
            CountryCode = this.CountryCode,
            CustomerName = this.CustomerName,
            CustomerEmail = this.CustomerEmail,
            CustomerVatNumber = this.CustomerVatNumber,
            Status = InvoiceStatus.Paid,
            IsPiiAnonymized = this.IsPiiAnonymized,
            ExternalPaymentId = this.ExternalPaymentId,
            IssuedAtUtc = issuedAtUtc
        };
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
