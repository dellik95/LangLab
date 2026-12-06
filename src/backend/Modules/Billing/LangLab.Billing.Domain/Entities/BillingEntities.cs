using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Billing.Domain.Entities;

public sealed class BillingPlan : Entity<Guid>
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Currency { get; private set; } = "EUR";
    public int MonthlyPriceCents { get; private set; }
    public int AnnualPriceCents { get; private set; }
    public string? StripeMonthlyPriceId { get; private set; }
    public string? StripeAnnualPriceId { get; private set; }
    public string FeaturesJson { get; private set; } = "[]";
    public bool IsActive { get; private set; } = true;
    public int DisplayOrder { get; private set; }

    private BillingPlan() { }

    public static BillingPlan Create(
        Guid id,
        string code,
        string name,
        int monthlyPriceCents,
        int annualPriceCents,
        string featuresJson,
        int displayOrder,
        string? stripeMonthlyPriceId = null,
        string? stripeAnnualPriceId = null) => new()
    {
        Id = id == Guid.Empty ? Guid.CreateVersion7() : id,
        Code = code.Trim().ToLowerInvariant(),
        Name = name.Trim(),
        Currency = "EUR",
        MonthlyPriceCents = Math.Max(0, monthlyPriceCents),
        AnnualPriceCents = Math.Max(0, annualPriceCents),
        StripeMonthlyPriceId = stripeMonthlyPriceId,
        StripeAnnualPriceId = stripeAnnualPriceId,
        FeaturesJson = string.IsNullOrWhiteSpace(featuresJson) ? "[]" : featuresJson,
        IsActive = true,
        DisplayOrder = displayOrder
    };

    public int GetAmountCents(BillingCycle cycle) =>
        cycle == BillingCycle.Annual ? AnnualPriceCents : MonthlyPriceCents;
}

public sealed class BillingCustomer : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string Provider { get; private set; } = "dev";
    public string ExternalCustomerId { get; private set; } = string.Empty;
    public string CountryCode { get; private set; } = "UA";
    public string? VatNumber { get; private set; }
    public string BillingName { get; private set; } = string.Empty;
    public string BillingEmail { get; private set; } = string.Empty;
    public bool IsAnonymized { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private BillingCustomer() { }

    public static BillingCustomer Create(
        Guid userId,
        string provider,
        string externalCustomerId,
        string countryCode,
        string? vatNumber,
        string billingName,
        string billingEmail,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalCustomerId = externalCustomerId.Trim(),
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant(),
        VatNumber = string.IsNullOrWhiteSpace(vatNumber) ? null : vatNumber.Trim().ToUpperInvariant(),
        BillingName = billingName.Trim(),
        BillingEmail = billingEmail.Trim(),
        IsAnonymized = false,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc
    };

    public void UpdateTaxProfile(string countryCode, string? vatNumber, string billingName, string billingEmail, DateTimeOffset nowUtc)
    {
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? CountryCode : countryCode.Trim().ToUpperInvariant();
        VatNumber = string.IsNullOrWhiteSpace(vatNumber) ? null : vatNumber.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(billingName)) BillingName = billingName.Trim();
        if (!string.IsNullOrWhiteSpace(billingEmail)) BillingEmail = billingEmail.Trim();
        UpdatedAtUtc = nowUtc;
    }

    public void AnonymizePii(DateTimeOffset nowUtc)
    {
        BillingName = "Deleted Customer (GDPR)";
        BillingEmail = $"deleted-{UserId:N}@anonymized.local";
        VatNumber = null;
        IsAnonymized = true;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class Subscription : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string PlanCode { get; private set; } = "free";
    public BillingCycle BillingCycle { get; private set; } = BillingCycle.Monthly;
    public SubscriptionStatus Status { get; private set; } = SubscriptionStatus.Incomplete;
    public string Provider { get; private set; } = "dev";
    public string ExternalSubscriptionId { get; private set; } = string.Empty;
    public string? CheckoutSessionId { get; private set; }
    public DateTimeOffset CurrentPeriodStartUtc { get; private set; }
    public DateTimeOffset CurrentPeriodEndUtc { get; private set; }
    public DateTimeOffset? GracePeriodEndUtc { get; private set; }
    public bool CancelAtPeriodEnd { get; private set; }
    public DateTimeOffset? CanceledAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private Subscription() { }

    public static Subscription CreatePending(
        Guid userId,
        string planCode,
        BillingCycle cycle,
        string provider,
        string checkoutSessionId,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        PlanCode = planCode.Trim().ToLowerInvariant(),
        BillingCycle = cycle,
        Status = SubscriptionStatus.Incomplete,
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalSubscriptionId = $"sub_pending_{Guid.NewGuid():N}"[..28],
        CheckoutSessionId = checkoutSessionId,
        CurrentPeriodStartUtc = nowUtc,
        CurrentPeriodEndUtc = cycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1),
        CancelAtPeriodEnd = false,
        CreatedAtUtc = nowUtc,
        UpdatedAtUtc = nowUtc
    };

    public void Activate(string externalSubscriptionId, DateTimeOffset periodStartUtc, DateTimeOffset periodEndUtc, DateTimeOffset nowUtc)
    {
        ExternalSubscriptionId = string.IsNullOrWhiteSpace(externalSubscriptionId) ? ExternalSubscriptionId : externalSubscriptionId.Trim();
        Status = SubscriptionStatus.Active;
        CurrentPeriodStartUtc = periodStartUtc;
        CurrentPeriodEndUtc = periodEndUtc;
        GracePeriodEndUtc = null;
        CancelAtPeriodEnd = false;
        CanceledAtUtc = null;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkPastDue(DateTimeOffset graceEndUtc, DateTimeOffset nowUtc)
    {
        Status = SubscriptionStatus.PastDue;
        GracePeriodEndUtc = graceEndUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void ScheduleCancelAtPeriodEnd(DateTimeOffset nowUtc)
    {
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void Resume(DateTimeOffset nowUtc)
    {
        CancelAtPeriodEnd = false;
        CanceledAtUtc = null;
        if (Status == SubscriptionStatus.Canceled && CurrentPeriodEndUtc > nowUtc)
        {
            Status = SubscriptionStatus.Active;
        }
        UpdatedAtUtc = nowUtc;
    }

    public void CancelImmediately(DateTimeOffset nowUtc)
    {
        Status = SubscriptionStatus.Canceled;
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkRefunded(DateTimeOffset nowUtc)
    {
        Status = SubscriptionStatus.Refunded;
        CancelAtPeriodEnd = true;
        CanceledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class WithdrawalConsent : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public Guid SubscriptionId { get; private set; }
    public string CheckoutSessionId { get; private set; } = string.Empty;
    public string CountryCode { get; private set; } = "UA";
    public decimal VatRatePercent { get; private set; }
    public bool WaiverAccepted { get; private set; }
    public string WaiverTextVersion { get; private set; } = "eu-crd-art16m-v1";
    public string? MaskedIp { get; private set; }
    public DateTimeOffset AcceptedAtUtc { get; private set; }

    private WithdrawalConsent() { }

    public static WithdrawalConsent Create(
        Guid userId,
        Guid subscriptionId,
        string checkoutSessionId,
        string countryCode,
        decimal vatRatePercent,
        string? maskedIp,
        DateTimeOffset acceptedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        SubscriptionId = subscriptionId,
        CheckoutSessionId = checkoutSessionId,
        CountryCode = string.IsNullOrWhiteSpace(countryCode) ? "UA" : countryCode.Trim().ToUpperInvariant(),
        VatRatePercent = vatRatePercent,
        WaiverAccepted = true,
        WaiverTextVersion = "eu-crd-art16m-v1",
        MaskedIp = maskedIp,
        AcceptedAtUtc = acceptedAtUtc
    };
}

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

    public void MarkRefunded() => Status = InvoiceStatus.Refunded;

    // EU 10-year tax retention: anonymize PII while strictly preserving invoice number, VAT, country, totals & date (#120)
    public void AnonymizePii()
    {
        CustomerName = "GDPR Anonymized Customer";
        CustomerEmail = "anonymized@gdpr.local";
        CustomerVatNumber = null;
        IsPiiAnonymized = true;
    }
}

public sealed class BillingWebhookEvent : Entity<Guid>
{
    public string Provider { get; private set; } = "stripe";
    public string ExternalEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string PayloadHash { get; private set; } = string.Empty;
    public string Status { get; private set; } = "Processed";
    public DateTimeOffset ProcessedAtUtc { get; private set; }

    private BillingWebhookEvent() { }

    public static BillingWebhookEvent Create(
        string provider,
        string externalEventId,
        string eventType,
        string payloadHash,
        string status,
        DateTimeOffset processedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        Provider = provider.Trim().ToLowerInvariant(),
        ExternalEventId = externalEventId.Trim(),
        EventType = eventType.Trim(),
        PayloadHash = payloadHash.Trim(),
        Status = status.Trim(),
        ProcessedAtUtc = processedAtUtc
    };
}
