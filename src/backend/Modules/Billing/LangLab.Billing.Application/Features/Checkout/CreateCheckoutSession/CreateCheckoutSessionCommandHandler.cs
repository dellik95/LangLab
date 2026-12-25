using System.Text.Json;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Domain.Tax;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;

public sealed class CreateCheckoutSessionCommandHandler(
    ICheckoutStore repository,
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
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (!paymentGateway.IsEnabled || request.Embedded && !paymentGateway.SupportsEmbeddedCheckout)
        {
            return (DomainFailure)new ForbiddenFailure(
                BillingErrorCodes.PaymentsDisabled,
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

        var identity = CheckoutRequestIdentity.Create(idempotencyKey, request);
        if (identity is null)
            return (DomainFailure)ValidationFailure.ForField(CheckoutHeaders.IdempotencyKey,
                "A single, non-empty checkout idempotency key is required.", BillingErrorCodes.InvalidCheckoutKey);

        var nowUtc = clock.UtcNow;
        var intent = await repository.FindCheckoutAsync(userId, identity.KeyHash, cancellationToken);
        if (intent is not null && intent.RequestHash != identity.RequestHash) return KeyConflict();

        var planCode = request.PlanCode?.Trim().ToLowerInvariant() ?? string.Empty;
        var plan = PlanCodes.IsValid(planCode)
            ? await repository.FindPlanByCodeAsync(PlanCodes.Normalize(planCode), cancellationToken)
            : null;
        if (plan is null)
        {
            return (DomainFailure)new NotFoundFailure(BillingErrorCodes.PlanNotFound, $"Billing plan '{planCode}' not found.");
        }

        if (plan.RequiresQuote)
            return (DomainFailure)ValidationFailure.ForField("planCode", "This plan requires a quote.", BillingErrorCodes.QuoteRequired);

        if (intent is not null && await ReplayOrConflictAsync(intent, identity, cancellationToken) is { } replay) return replay;

        var cycle = string.Equals(request.BillingCycle?.Trim(), nameof(BillingCycle.Annual), StringComparison.OrdinalIgnoreCase)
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

        if (customer is { IsAnonymized: true })
            return (DomainFailure)new ForbiddenFailure(BillingErrorCodes.PaymentsDisabled, "This account is closed.");

        if (intent is null)
        {
            intent = CheckoutIntent.Start(userId, identity.KeyHash, identity.RequestHash, plan.Code,
                cycle, paymentGateway.ProviderName, vat, maskedIp, nowUtc);
            repository.AddCheckout(intent);
            if (customer is null)
            {
                customer = BillingCustomer.Create(userId, paymentGateway.ProviderName,
                    BillingCustomer.PendingReference(userId), vat.CountryCode, request.VatNumber,
                    string.IsNullOrWhiteSpace(userDisplayName) ? userEmail : userDisplayName, userEmail, nowUtc);
                await repository.AddCustomerAsync(customer, cancellationToken);
            }
            else
            {
                customer.UpdateTaxProfile(vat.CountryCode, request.VatNumber, userDisplayName, userEmail, nowUtc);
            }
        }
        else
        {
            if (customer is null || intent.Subscription.Provider != paymentGateway.ProviderName ||
                intent.SubtotalCents != vat.SubtotalCents || intent.VatAmountCents != vat.VatAmountCents ||
                intent.CountryCode != vat.CountryCode || intent.ReverseChargeApplied != vat.ReverseChargeApplied)
                return KeyConflict();
            if (!intent.TryResume(nowUtc)) return InProgress();
        }

        // A unique key and an optimistic version decide who may send this attempt.
        // SaveChanges has completed before Stripe is called. No transaction spans the network.
        if (!await repository.TrySaveCheckoutAsync(cancellationToken))
            return await ReadWinnerAsync(userId, identity, cancellationToken);

        var baseUrl = publicBaseUrl.TrimEnd('/');
        var defaultSuccessUrl = $"{baseUrl}/pricing/success?session_id={{CHECKOUT_SESSION_ID}}";
        var defaultCancelUrl = $"{baseUrl}/pricing/cancel";
        var successUrl = ResolveSafeRedirectUrl(request.SuccessUrl, baseUrl, defaultSuccessUrl);
        var cancelUrl = ResolveSafeRedirectUrl(request.CancelUrl, baseUrl, defaultCancelUrl);

        var gatewayRequest = new PaymentGatewayCheckoutRequest(
            intent.Id, userId, userEmail, customer.BillingName, intent.Subscription.PlanCode, plan.Name,
            cycle, vat.TotalCents, plan.Currency, vat.CountryCode,
            successUrl, cancelUrl, cycle == BillingCycle.Annual ? plan.StripeAnnualPriceId : plan.StripeMonthlyPriceId,
            customer.LinkedCustomerId(paymentGateway.ProviderName), request.Embedded, request.DarkMode);
        return await SendAsync(intent, identity, gatewayRequest, cancellationToken);
    }

    private async Task<Outcome<CheckoutSessionResponseDto>> SendAsync(CheckoutIntent intent,
        CheckoutRequestIdentity identity, PaymentGatewayCheckoutRequest request, CancellationToken ct)
    {
        PaymentGatewayCheckoutResult result;
        try
        {
            result = await paymentGateway.CreateCheckoutSessionAsync(request, ct);
            if (result.Provider != intent.Subscription.Provider || string.IsNullOrWhiteSpace(result.SessionId)
                || result.SessionId.Length > BillingLimits.ExternalIdMaxLength || result.SessionId != result.SessionId.Trim()
                || result.State != CheckoutSessionState.Open
                || (request.Embedded
                    ? result.EmbeddedCheckout is null || result.CheckoutUrl is not null
                    : !Uri.TryCreate(result.CheckoutUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidOperationException("Invalid gateway response.");
        }
        catch (Exception ex) when (IsGatewayError(ex, ct))
        {
            intent.ReleaseAttempt();
            if (!await repository.TrySaveCheckoutAsync(ct))
                return await ReadWinnerAsync(intent.UserId, identity, ct);
            return GatewayError();
        }

        var consent = intent.AttachSession(result.SessionId, result.CheckoutUrl, result.ExpiresAtUtc);
        if (consent is not null) await repository.AddWithdrawalConsentAsync(consent, ct);
        if (!await repository.TrySaveCheckoutAsync(ct))
            return await ReadWinnerAsync(intent.UserId, identity, ct);
        return intent.CanReplay(clock.UtcNow) ? Response(intent, result.EmbeddedCheckout) : Expired();
    }

    private async Task<Outcome<CheckoutSessionResponseDto>> ReadWinnerAsync(
        Guid userId, CheckoutRequestIdentity identity, CancellationToken ct)
    {
        var winner = await repository.FindCheckoutAsync(userId, identity.KeyHash, ct);
        if (winner is not null && await ReplayOrConflictAsync(winner, identity, ct) is { } replay) return replay;
        return InProgress();
    }

    // Only an unbound intent without an active attempt may be submitted again.
    private async Task<Outcome<CheckoutSessionResponseDto>?> ReplayOrConflictAsync(CheckoutIntent intent,
        CheckoutRequestIdentity identity, CancellationToken ct)
    {
        var now = clock.UtcNow;
        if (intent.RequestHash != identity.RequestHash) return KeyConflict();
        if (!intent.CanReplay(now)) return Expired();
        if (intent.CheckoutUrl is not null) return Response(intent);
        if (intent.Subscription.CheckoutSessionId is { } sessionId)
        {
            if (!identity.Embedded || intent.Subscription.Status != SubscriptionStatus.Incomplete)
                return AlreadyConfirmed();
            // Only replay the owner's bound session. Never persist the client secret or create a replacement.
            try
            {
                var session = await paymentGateway.GetEmbeddedCheckoutAsync(sessionId, ct);
                if (session.SessionId != sessionId || session.Provider != intent.Subscription.Provider) return GatewayError();
                if (session.State == CheckoutSessionState.Complete) return AlreadyConfirmed();
                if (session.State == CheckoutSessionState.Expired || !intent.CanReplay(clock.UtcNow)) return Expired();
                if (session.EmbeddedCheckout is null) return GatewayError();
                return Response(intent, session.EmbeddedCheckout);
            }
            catch (Exception ex) when (IsGatewayError(ex, ct))
            {
                return GatewayError();
            }
        }
        if (intent.AttemptUntilUtc > now) return InProgress();
        return null;
    }

    private static CheckoutSessionResponseDto Response(CheckoutIntent intent, EmbeddedCheckoutDto? embedded = null) =>
        new(intent.Subscription.Provider, intent.Subscription.CheckoutSessionId!, intent.CheckoutUrl,
            new VatBreakdownDto(intent.CountryCode, intent.VatRatePercent, intent.SubtotalCents,
                intent.VatAmountCents, intent.SubtotalCents + intent.VatAmountCents, intent.ReverseChargeApplied), embedded);

    private static bool IsGatewayError(Exception ex, CancellationToken ct) =>
        !ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException
            or InvalidOperationException or JsonException or KeyNotFoundException;

    private static DomainFailure GatewayError() => new UnexpectedFailure(BillingErrorCodes.GatewayError,
        "Checkout could not be confirmed. Retry with the same idempotency key.");

    private static DomainFailure KeyConflict() => new ConflictFailure(BillingErrorCodes.CheckoutKeyConflict,
        "This checkout key belongs to a different request or price.");
    private static DomainFailure InProgress() => new ConflictFailure(BillingErrorCodes.CheckoutInProgress,
        "Checkout is in progress. Retry with the same key.");
    private static DomainFailure Expired() => new ConflictFailure(BillingErrorCodes.CheckoutExpired,
        "The checkout has expired. Start a new checkout.");
    private static DomainFailure AlreadyConfirmed() => new ConflictFailure(BillingErrorCodes.CheckoutConfirmed,
        "Stripe has already confirmed this session. Check your subscription.");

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
