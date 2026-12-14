using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Billing.Application.Payments;

public sealed class PaymentSettlement(IBillingRepository repository, IUserBillingPlanSync planSync, IClock clock)
{
    internal async Task ActivateSubscriptionAndIssueInvoiceAsync(
        Subscription subscription,
        string externalPaymentRef,
        CancellationToken cancellationToken,
        string? externalSubscriptionId = null,
        string? externalCustomerId = null,
        string? customerCountryCode = null,
        string? customerVatNumber = null,
        string? customerName = null,
        string? customerEmail = null)
    {
        var nowUtc = clock.UtcNow;
        var periodEnd = subscription.BillingCycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1);
        var resolvedSubId = !string.IsNullOrWhiteSpace(externalSubscriptionId)
            ? externalSubscriptionId.Trim()
            : $"sub_{subscription.Id:N}"[..24];
        subscription.Activate(resolvedSubId, nowUtc, periodEnd, nowUtc);

        var plan = await repository.FindPlanByCodeAsync(subscription.PlanCode, cancellationToken);
        var customer = await repository.FindCustomerByUserIdAsync(subscription.UserId, cancellationToken);
        if (customer is not null)
        {
            if (!string.IsNullOrWhiteSpace(externalCustomerId))
            {
                customer.LinkExternalCustomer(subscription.Provider, externalCustomerId, nowUtc);
            }

            if (!string.IsNullOrWhiteSpace(customerCountryCode)
                || !string.IsNullOrWhiteSpace(customerVatNumber)
                || !string.IsNullOrWhiteSpace(customerName)
                || !string.IsNullOrWhiteSpace(customerEmail))
            {
                customer.UpdateTaxProfile(
                    customerCountryCode ?? customer.CountryCode,
                    customerVatNumber ?? customer.VatNumber,
                    customerName ?? customer.BillingName,
                    customerEmail ?? customer.BillingEmail,
                    nowUtc);
            }
        }
        var grossCents = plan?.GetAmountCents(subscription.BillingCycle) ?? 999;
        var vat = EuVatCalculator.CalculateFromGrossCents(grossCents, customer?.CountryCode, customer?.VatNumber);
        var invNum = await repository.NextInvoiceNumberAsync(nowUtc.Year, cancellationToken);

        var invoice = Invoice.CreatePaidInvoice(
            invoiceNumber: invNum,
            userId: subscription.UserId,
            subscriptionId: subscription.Id,
            planCode: subscription.PlanCode,
            subtotalCents: vat.SubtotalCents,
            vatRatePercent: vat.VatRatePercent,
            vatAmountCents: vat.VatAmountCents,
            totalCents: vat.TotalCents,
            countryCode: vat.CountryCode,
            customerName: customer?.BillingName ?? "LangLab Learner",
            customerEmail: customer?.BillingEmail ?? "learner@langlab.local",
            customerVatNumber: customer?.VatNumber,
            externalPaymentId: externalPaymentRef,
            issuedAtUtc: nowUtc);

        await repository.AddInvoiceAsync(invoice, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        // Immediately grant entitlements & invalidate cache (#100, #101)
        await planSync.SyncUserPlanAsync(subscription.UserId, subscription.PlanCode, cancellationToken);
    }

    internal async Task<Invoice?> IssueRefundAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var invoice = await repository.FindInvoiceByIdAsync(invoiceId, cancellationToken);
        if (invoice is null || invoice.Kind != InvoiceKind.Invoice || invoice.Status == InvoiceStatus.Refunded)
        {
            return null;
        }

        var nowUtc = clock.UtcNow;
        invoice.MarkRefunded();

        var creditNoteNum = await repository.NextInvoiceNumberAsync(nowUtc.Year, cancellationToken);
        var creditNote = Invoice.CreateCreditNote(creditNoteNum, invoice, nowUtc);
        await repository.AddInvoiceAsync(creditNote, cancellationToken);

        if (invoice.SubscriptionId.HasValue)
        {
            var sub = await repository.FindSubscriptionByIdAsync(invoice.SubscriptionId.Value, cancellationToken);
            sub?.MarkRefunded(nowUtc);
        }

        // Immediately revoke paid entitlements on refund (#120)
        await planSync.SyncUserPlanAsync(invoice.UserId, PlanCodes.Free, cancellationToken);
        return creditNote;
    }
}
