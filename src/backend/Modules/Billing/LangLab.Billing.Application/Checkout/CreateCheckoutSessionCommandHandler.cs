using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Checkout;

public sealed class CreateCheckoutSessionCommandHandler(
    IBillingRepository repository,
    IPaymentGateway paymentGateway,
    IClock clock)
{
    public async Task<Outcome<CheckoutSessionResponseDto>> HandleAsync(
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

        var customer = await repository.FindCustomerByUserIdAsync(userId, cancellationToken);
        var resolvedCountry = !string.IsNullOrWhiteSpace(request.CountryCode)
            ? request.CountryCode
            : customer?.CountryCode;
        var vat = EuVatCalculator.CalculateFromGrossCents(grossCents, resolvedCountry, request.VatNumber);
        var nowUtc = clock.UtcNow;

        var placeholderCustomerId = $"cus_{userId:N}"[..20];
        var existingExternalCustomerId =
            customer is not null
            && string.Equals(customer.Provider, paymentGateway.ProviderName, StringComparison.OrdinalIgnoreCase)
            && customer.ExternalCustomerId.StartsWith("cus_", StringComparison.Ordinal)
            && !string.Equals(customer.ExternalCustomerId, placeholderCustomerId, StringComparison.Ordinal)
                ? customer.ExternalCustomerId
                : null;

        if (customer is null)
        {
            customer = BillingCustomer.Create(
                userId,
                paymentGateway.ProviderName,
                placeholderCustomerId,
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
                cycle == BillingCycle.Annual ? plan.StripeAnnualPriceId : plan.StripeMonthlyPriceId,
                existingExternalCustomerId),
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
}
