namespace LangLab.Billing.Application;

public sealed record InvoiceDto(
    Guid Id,
    string InvoiceNumber,
    string Kind,
    Guid? RelatedInvoiceId,
    string PlanCode,
    string Currency,
    int SubtotalCents,
    decimal VatRatePercent,
    int VatAmountCents,
    int TotalCents,
    string CountryCode,
    string CustomerName,
    string Status,
    DateTimeOffset IssuedAtUtc);

public sealed record AdminRefundRequest(string? Reason);
