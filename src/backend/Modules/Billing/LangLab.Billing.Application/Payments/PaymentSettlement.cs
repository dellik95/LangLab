using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Billing.Application.Payments;

public sealed class PaymentSettlement(IBillingRepository repository, IBillingPlanDispatcher dispatcher, IClock clock)
{
    internal async Task StageActivationAsync(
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
        if (customer is { IsAnonymized: false })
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
    }

    internal async Task<Invoice> StageRefundAsync(Invoice invoice, Subscription? subscription, int cumulativeCents, CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;

        var creditNoteNum = await repository.NextInvoiceNumberAsync(nowUtc.Year, cancellationToken);
        var creditNote = invoice.ApplyRefund(creditNoteNum, cumulativeCents, nowUtc);
        await repository.AddInvoiceAsync(creditNote, cancellationToken);

        if (cumulativeCents == invoice.TotalCents) subscription?.MarkRefunded(nowUtc);
        return creditNote;
    }

    internal async Task<bool> CommitAsync(Guid? subscriptionId, Guid messageId, CancellationToken cancellationToken)
    {
        if (subscriptionId is { } id)
            await repository.StagePlanChangeAsync(id, messageId, clock.UtcNow, cancellationToken);

        return await repository.TrySaveSettlementAsync(cancellationToken);
    }

    internal Task<bool> DeliverAsync(Guid messageId, CancellationToken cancellationToken) =>
        dispatcher.TryDeliverAsync(messageId, cancellationToken);
}
