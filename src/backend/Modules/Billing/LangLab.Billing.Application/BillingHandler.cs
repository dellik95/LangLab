using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;

namespace LangLab.Billing.Application;

public sealed class BillingHandler(
    IBillingRepository repository,
    IPaymentGateway paymentGateway,
    IUserBillingPlanSync planSync,
    IClock clock,
    IInvoicePdfRenderer pdfRenderer)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public BillingStatusDto GetBillingStatus() =>
        new(paymentGateway.ProviderName, paymentGateway.IsEnabled, paymentGateway.IsDevMode);

    public async Task<IReadOnlyList<BillingPlanDto>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        return plans.Select(MapPlan).ToArray();
    }

    public async Task<Outcome<CheckoutSessionResponseDto>> CreateCheckoutSessionAsync(
        Guid userId,
        string userEmail,
        string userDisplayName,
        CreateCheckoutRequest request,
        string? maskedIp,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.IsEnabled)
        {
            return (DomainFailure)new ForbiddenFailure(
                "BILLING_PAYMENTS_DISABLED",
                "Online payments are disabled on this environment. Configure Stripe credentials to accept subscriptions.");
        }

        // Mandatory EU Consumer Rights Directive Art. 16(m) waiver (#120 [BILL-EU])
        if (!request.WithdrawalWaiverAccepted)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "withdrawalWaiverAccepted",
                "You must acknowledge immediate digital service access and waiver of the 14-day withdrawal right.",
                BillingErrorCodes.WithdrawalConsentRequired);
        }

        var planCode = request.PlanCode?.Trim().ToLowerInvariant() ?? string.Empty;
        var plan = await repository.FindPlanByCodeAsync(planCode, cancellationToken);
        if (plan is null)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.PlanNotFound, $"Billing plan '{planCode}' not found.");
        }

        var cycle = string.Equals(request.BillingCycle, "annual", StringComparison.OrdinalIgnoreCase)
            ? BillingCycle.Annual
            : BillingCycle.Monthly;
        var grossCents = plan.GetAmountCents(cycle);
        if (grossCents <= 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "planCode",
                "Free plan does not require checkout.",
                BillingErrorCodes.PlanNotBillable);
        }

        var vat = EuVatCalculator.CalculateFromGrossCents(grossCents, request.CountryCode, request.VatNumber);
        var nowUtc = clock.UtcNow;

        var customer = await repository.FindCustomerByUserIdAsync(userId, cancellationToken);
        if (customer is null)
        {
            customer = BillingCustomer.Create(
                userId,
                paymentGateway.ProviderName,
                $"cus_{userId:N}"[..20],
                vat.CountryCode,
                request.VatNumber,
                string.IsNullOrWhiteSpace(userDisplayName) ? userEmail : userDisplayName,
                userEmail,
                nowUtc);
            await repository.AddCustomerAsync(customer, cancellationToken);
        }
        else
        {
            customer.UpdateTaxProfile(vat.CountryCode, request.VatNumber, userDisplayName, userEmail, nowUtc);
        }

        var baseUrl = publicBaseUrl.TrimEnd('/');
        var defaultSuccessUrl = $"{baseUrl}/pricing/success?session_id={{CHECKOUT_SESSION_ID}}";
        var defaultCancelUrl = $"{baseUrl}/pricing/cancel";
        var successUrl = ResolveSafeRedirectUrl(request.SuccessUrl, baseUrl, defaultSuccessUrl);
        var cancelUrl = ResolveSafeRedirectUrl(request.CancelUrl, baseUrl, defaultCancelUrl);

        var gatewayResult = await paymentGateway.CreateCheckoutSessionAsync(
            new PaymentGatewayCheckoutRequest(
                userId,
                userEmail,
                customer.BillingName,
                plan.Code,
                plan.Name,
                cycle.ToString().ToLowerInvariant(),
                vat.TotalCents,
                plan.Currency,
                vat.CountryCode,
                successUrl,
                cancelUrl,
                cycle == BillingCycle.Annual ? plan.StripeAnnualPriceId : plan.StripeMonthlyPriceId),
            cancellationToken);

        var subscription = Subscription.CreatePending(
            userId,
            plan.Code,
            cycle,
            gatewayResult.Provider,
            gatewayResult.SessionId,
            nowUtc);

        await repository.AddSubscriptionAsync(subscription, cancellationToken);
        await repository.AddWithdrawalConsentAsync(
            WithdrawalConsent.Create(
                userId,
                subscription.Id,
                gatewayResult.SessionId,
                vat.CountryCode,
                vat.VatRatePercent,
                maskedIp,
                nowUtc),
            cancellationToken);

        await repository.SaveChangesAsync(cancellationToken);

        return new CheckoutSessionResponseDto(
            gatewayResult.Provider,
            gatewayResult.SessionId,
            gatewayResult.CheckoutUrl,
            gatewayResult.IsDevMode,
            new VatBreakdownDto(vat.CountryCode, vat.VatRatePercent, vat.SubtotalCents, vat.VatAmountCents,
                vat.TotalCents, vat.ReverseChargeApplied));
    }

    public async Task<Outcome<SubscriptionDto>> CompleteDevCheckoutAsync(
        Guid userId,
        string sessionId,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.IsDevMode)
        {
            return (DomainFailure)new ForbiddenFailure(
                "DEV_PAYMENTS_DISABLED",
                "Dev checkout completion is disabled on this environment.");
        }

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return (DomainFailure)ValidationFailure.ForField("sessionId", "Checkout session ID is required.", BillingErrorCodes.InvalidCheckoutSession);
        }

        var subscription = await repository.FindSubscriptionByCheckoutSessionIdAsync(sessionId.Trim(), cancellationToken);
        if (subscription is null || subscription.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.InvalidCheckoutSession, "Checkout session not found.");
        }

        if (subscription.Status == SubscriptionStatus.Active)
        {
            return MapSubscription(subscription);
        }

        await ActivateSubscriptionAndIssueInvoiceAsync(subscription, $"evt_dev_{sessionId}", cancellationToken);
        return MapSubscription(subscription);
    }

    public async Task<Outcome<WebhookHandleResultDto>> HandleWebhookAsync(
        string provider,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.VerifyWebhookSignature(rawPayload, signatureHeader))
        {
            return (DomainFailure)new UnauthorizedFailure(BillingErrorCodes.InvalidWebhookSignature, "Invalid webhook signature.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(rawPayload);
        }
        catch (JsonException)
        {
            return (DomainFailure)ValidationFailure.ForField("payload", "Malformed webhook JSON.");
        }

        using (doc)
        {
            var root = doc.RootElement;
            var eventId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
            var eventType = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
            {
                return (DomainFailure)ValidationFailure.ForField("payload", "Webhook must include 'id' and 'type'.");
            }

            if (await repository.WebhookEventExistsAsync(provider, eventId, cancellationToken))
            {
                return new WebhookHandleResultDto("DuplicateIgnored", eventType, AlreadyProcessed: true);
            }

            var dataObj = root.TryGetProperty("data", out var dEl) && dEl.TryGetProperty("object", out var oEl)
                ? oEl
                : root;

            var nowUtc = clock.UtcNow;
            switch (eventType)
            {
                case "checkout.session.completed":
                {
                    var sessionId = dataObj.TryGetProperty("id", out var sidEl) ? sidEl.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(sessionId))
                    {
                        var sub = await repository.FindSubscriptionByCheckoutSessionIdAsync(sessionId, cancellationToken);
                        if (sub is not null && sub.Status != SubscriptionStatus.Active)
                        {
                            await ActivateSubscriptionAndIssueInvoiceAsync(sub, eventId, cancellationToken);
                        }
                    }
                    break;
                }
                case "invoice.payment_failed":
                {
                    if (dataObj.TryGetProperty("subscriptionId", out var subIdEl) && Guid.TryParse(subIdEl.GetString(), out var subId))
                    {
                        var sub = await repository.FindSubscriptionByIdAsync(subId, cancellationToken);
                        sub?.MarkPastDue(nowUtc.AddDays(5), nowUtc);
                    }
                    break;
                }
                case "customer.subscription.deleted":
                {
                    if (dataObj.TryGetProperty("subscriptionId", out var subIdEl) && Guid.TryParse(subIdEl.GetString(), out var subId))
                    {
                        var sub = await repository.FindSubscriptionByIdAsync(subId, cancellationToken);
                        if (sub is not null)
                        {
                            sub.CancelImmediately(nowUtc);
                            await planSync.SyncUserPlanAsync(sub.UserId, PlanCodes.Free, cancellationToken);
                        }
                    }
                    break;
                }
                case "charge.refunded":
                {
                    if (dataObj.TryGetProperty("invoiceId", out var invIdEl) && Guid.TryParse(invIdEl.GetString(), out var invId))
                    {
                        await IssueRefundInternalAsync(invId, cancellationToken);
                    }
                    break;
                }
            }

            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawPayload))).ToLowerInvariant();
            await repository.AddWebhookEventAsync(
                BillingWebhookEvent.Create(provider, eventId, eventType, payloadHash, "Processed", nowUtc),
                cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);

            return new WebhookHandleResultDto("Processed", eventType, AlreadyProcessed: false);
        }
    }

    public async Task<SubscriptionDto?> GetMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        return sub is null ? null : MapSubscription(sub);
    }

    public async Task<Outcome<SubscriptionDto>> CancelMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.SubscriptionNotFound, "No active subscription found.");
        }

        sub.ScheduleCancelAtPeriodEnd(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    public async Task<Outcome<SubscriptionDto>> ResumeMySubscriptionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var sub = await repository.FindLatestSubscriptionForUserAsync(userId, cancellationToken);
        if (sub is null || sub.Status != SubscriptionStatus.Active || !sub.CancelAtPeriodEnd)
        {
            return (DomainFailure)new ConflictFailure("SUBSCRIPTION_NOT_RESUMABLE", "Only an active subscription scheduled for cancellation can be resumed.");
        }

        sub.Resume(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapSubscription(sub);
    }

    public async Task<PortalSessionDto> CreatePortalSessionAsync(
        Guid userId,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var customer = await repository.FindCustomerByUserIdAsync(userId, cancellationToken);
        var returnUrl = $"{publicBaseUrl.TrimEnd('/')}/app/profile";
        var url = await paymentGateway.CreateCustomerPortalUrlAsync(
            customer?.ExternalCustomerId ?? $"cus_{userId:N}"[..20],
            returnUrl,
            cancellationToken);
        return new PortalSessionDto(url, paymentGateway.ProviderName);
    }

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
        var creditNote = await IssueRefundInternalAsync(invoiceId, cancellationToken);
        if (creditNote is null)
        {
            return (DomainFailure)new ConflictFailure(
                BillingErrorCodes.InvoiceAlreadyRefunded,
                "Invoice not found, already refunded, or is a credit note.");
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapInvoice(creditNote);
    }

    public async Task<AdminBillingOverviewDto> GetAdminOverviewAsync(CancellationToken cancellationToken = default)
    {
        var plans = await repository.GetActivePlansAsync(cancellationToken);
        var subs = await repository.GetRecentSubscriptionsAsync(30, cancellationToken);
        var invoices = await repository.GetRecentInvoicesAsync(30, cancellationToken);
        var totalActiveSubs = await repository.CountActiveSubscriptionsAsync(cancellationToken);
        var totalPaidRevenueCents = await repository.SumPaidRevenueCentsAsync(cancellationToken);

        return new AdminBillingOverviewDto(
            Plans: plans.Select(MapPlan).ToArray(),
            RecentSubscriptions: subs.Select(MapSubscription).ToArray(),
            RecentInvoices: invoices.Select(MapInvoice).ToArray(),
            TotalActiveSubscriptions: totalActiveSubs,
            TotalPaidRevenueCents: totalPaidRevenueCents,
            PaymentProvider: paymentGateway.ProviderName);
    }

    private static string ResolveSafeRedirectUrl(string? candidate, string allowedBaseUrl, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return fallback;
        }

        if (!Uri.TryCreate(candidate.Trim(), UriKind.Absolute, out var candidateUri)
            || !Uri.TryCreate(allowedBaseUrl, UriKind.Absolute, out var allowedUri))
        {
            return fallback;
        }

        return string.Equals(candidateUri.Scheme, allowedUri.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidateUri.Host, allowedUri.Host, StringComparison.OrdinalIgnoreCase)
            && candidateUri.Port == allowedUri.Port
            ? candidateUri.ToString()
            : fallback;
    }

    private async Task ActivateSubscriptionAndIssueInvoiceAsync(
        Subscription subscription,
        string externalPaymentRef,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.UtcNow;
        var periodEnd = subscription.BillingCycle == BillingCycle.Annual ? nowUtc.AddYears(1) : nowUtc.AddMonths(1);
        subscription.Activate($"sub_{subscription.Id:N}"[..24], nowUtc, periodEnd, nowUtc);

        var plan = await repository.FindPlanByCodeAsync(subscription.PlanCode, cancellationToken);
        var customer = await repository.FindCustomerByUserIdAsync(subscription.UserId, cancellationToken);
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

    private async Task<Invoice?> IssueRefundInternalAsync(Guid invoiceId, CancellationToken cancellationToken)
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

    private static BillingPlanDto MapPlan(BillingPlan p)
    {
        string[] features;
        try
        {
            features = JsonSerializer.Deserialize<string[]>(p.FeaturesJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            features = [];
        }

        return new BillingPlanDto(p.Id, p.Code, p.Name, p.Currency, p.MonthlyPriceCents, p.AnnualPriceCents, features, p.DisplayOrder);
    }

    private static SubscriptionDto MapSubscription(Subscription s) => new(
        s.Id, s.PlanCode, s.BillingCycle.ToString(), s.Status.ToString(), s.Provider,
        s.CurrentPeriodStartUtc, s.CurrentPeriodEndUtc, s.GracePeriodEndUtc, s.CancelAtPeriodEnd, s.CanceledAtUtc);

    private static InvoiceDto MapInvoice(Invoice i) => new(
        i.Id, i.InvoiceNumber, i.Kind.ToString(), i.RelatedInvoiceId, i.PlanCode, i.Currency,
        i.SubtotalCents, i.VatRatePercent, i.VatAmountCents, i.TotalCents,
        i.CountryCode, i.CustomerName, i.Status.ToString(), i.IssuedAtUtc);
}
