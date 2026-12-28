using System.Net;
using System.Security.Cryptography;
using System.Text;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Application.Features.Subscriptions.CancelMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.CreatePortalSession;
using LangLab.Billing.Application.Features.Subscriptions.GetMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.ResumeMySubscription;
using LangLab.Billing.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.TestFixtures;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Billing.Tests;

public sealed class StripePaymentGatewayTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("sk_test_fake", false)]
    [InlineData("pk_live_other", false)]
    [InlineData("pk_test_", false)]
    [InlineData("pk_test_public", true)]
    public void EmbeddedCheckout_RequiresAPublishableKeyForTheSameMode(string? key, bool expected)
    {
        Assert.Equal(expected, StripeFixture.Gateway(publishableKey: key).SupportsEmbeddedCheckout);
    }

    [Theory]
    [InlineData("expired", CheckoutSessionState.Expired)]
    [InlineData("complete", CheckoutSessionState.Complete)]
    public async Task EmbeddedReplay_ClosedSessionsNeverExposeAClientSecret(string status, CheckoutSessionState expected)
    {
        var handler = new CapturingHttpHandler($$"""
            {"id":"cs_saved","ui_mode":"embedded_page","status":"{{status}}","client_secret":"cs_saved_secret_unused"}
            """);
        var gateway = StripeFixture.Gateway(new SingleClientFactory(handler), "pk_test_public");
        var result = await gateway.GetEmbeddedCheckoutAsync("cs_saved", default);
        Assert.Equal(expected, result.State);
        Assert.Null(result.EmbeddedCheckout);
        Assert.Null(result.CheckoutUrl);
    }

    [Theory]
    [InlineData("cs_other", "cs_other_secret_value")]
    [InlineData("cs_saved", "cs_other_secret_value")]
    public async Task EmbeddedReplay_RejectsUnrelatedSessionsOrSecrets(string id, string secret)
    {
        var handler = new CapturingHttpHandler($$"""
            {"id":"{{id}}","ui_mode":"embedded_page","status":"open","client_secret":"{{secret}}"}
            """);
        var gateway = StripeFixture.Gateway(new SingleClientFactory(handler), "pk_test_public");
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.GetEmbeddedCheckoutAsync("cs_saved", default));
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("pending")]
    [InlineData("anonymized")]
    public async Task Portal_never_sends_unlinked_customers_to_Stripe(string scenario)
    {
        var userId = Guid.NewGuid();
        await using var db = new BillingDbContext(new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase(userId.ToString()).Options);
        if (scenario != "absent")
        {
            var reference = scenario switch
            {
                "pending" => BillingCustomer.PendingReference(userId),
                _ => "cus_linked"
            };
            var customer = BillingCustomer.Create(userId, BillingProviders.Stripe, reference, "ES", null,
                "User", "user@example.org", DateTimeOffset.UtcNow);
            if (scenario == "anonymized") customer.AnonymizePii(DateTimeOffset.UtcNow);
            db.Customers.Add(customer);
            await db.SaveChangesAsync();
        }

        var handler = new CreatePortalSessionCommandHandler(new BillingRepository(db), StripeFixture.Gateway());
        var result = await handler.HandleAsync(userId, "https://app.example.org");
        var failure = Assert.IsType<DomainFailure>(result.Value);
        Assert.Equal(BillingErrorCodes.CustomerNotLinked, Assert.IsType<ConflictFailure>(failure.Value).Code);
    }

    [Fact]
    public async Task CreateCheckoutSession_OmitsAutomaticTaxByDefault_AndIncludesItWhenConfigured()
    {
        var handler = new CapturingHttpHandler("""{"id":"cs_test_123","url":"https://checkout.stripe.com/c/pay/cs_test_123"}""");
        var factory = new SingleClientFactory(handler);

        // 1. Default AutomaticTaxEnabled=false works without Stripe Tax head_office setup
        var gatewayDefault = new StripePaymentGateway(
            factory,
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake" }
            }));

        var res = await gatewayDefault.CreateCheckoutSessionAsync(new PaymentGatewayCheckoutRequest(
            Guid.CreateVersion7(), Guid.NewGuid(), "student@langlab.local", "Student Name", "pro", "Pro Monthly",
            BillingCycle.Monthly, 999, "EUR", "ES",
            "http://localhost:5080/billing/success", "http://localhost:5080/billing/cancel", null));

        Assert.Equal("stripe", res.Provider);
        Assert.Equal("cs_test_123", res.SessionId);
        Assert.StartsWith("https://checkout.stripe.com/", res.CheckoutUrl);
        Assert.Equal("Bearer", handler.LastAuthScheme);
        Assert.DoesNotContain("automatic_tax", handler.LastBody ?? string.Empty);

        // 2. When AutomaticTaxEnabled=true, sends automatic_tax[enabled]=true
        var gatewayWithTax = new StripePaymentGateway(
            factory,
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake", AutomaticTaxEnabled = true }
            }));

        await gatewayWithTax.CreateCheckoutSessionAsync(new PaymentGatewayCheckoutRequest(
            Guid.CreateVersion7(), Guid.NewGuid(), "student@langlab.local", "Student Name", "pro", "Pro Monthly",
            BillingCycle.Monthly, 999, "EUR", "ES",
            "http://localhost:5080/billing/success", "http://localhost:5080/billing/cancel", "price_123"));

        Assert.Contains("automatic_tax%5Benabled%5D=true", handler.LastBody ?? string.Empty);
        Assert.Contains("line_items%5B0%5D%5Bprice%5D=price_123", handler.LastBody ?? string.Empty);
    }

    [Fact]
    public async Task CreateCheckoutSession_SurfacesStripeErrorMessageOnHttp400()
    {
        var handler = new CapturingHttpHandler(
            """{"error":{"type":"invalid_request_error","message":"Stripe Tax has not been activated."}}""",
            HttpStatusCode.BadRequest);
        var gateway = new StripePaymentGateway(
            new SingleClientFactory(handler),
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake" }
            }));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            gateway.CreateCheckoutSessionAsync(new PaymentGatewayCheckoutRequest(
                Guid.CreateVersion7(), Guid.NewGuid(), "student@langlab.local", "Student Name", "pro", "Pro Monthly",
                BillingCycle.Monthly, 999, "EUR", "ES", "http://localhost/ok", "http://localhost/cancel", null)));

        Assert.Contains("HTTP 400", ex.Message);
        Assert.Contains("Stripe Tax has not been activated.", ex.Message);
    }

    [Fact]
    public void VerifyWebhookSignature_ValidatesHmacSha256AndEnforcesReplayWindow()
    {
        const string secret = "whsec_test_signing_secret_12345";
        const string payload = """{"id":"evt_test_1","type":"checkout.session.completed"}""";

        var gateway = new StripePaymentGateway(
            new SingleClientFactory(new CapturingHttpHandler("{}")),
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake", WebhookSecret = secret }
            }));

        var nowTs = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var validSig = ComputeStripeHeader(nowTs, payload, secret);
        Assert.True(gateway.VerifyWebhookSignature(payload, validSig));

        // Tampered payload rejected
        Assert.False(gateway.VerifyWebhookSignature(payload + " ", validSig));

        // Wrong secret rejected
        Assert.False(gateway.VerifyWebhookSignature(payload, ComputeStripeHeader(nowTs, payload, "whsec_wrong")));

        // Expired timestamp (> 5 minutes replay window) rejected
        var oldTs = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds();
        Assert.False(gateway.VerifyWebhookSignature(payload, ComputeStripeHeader(oldTs, payload, secret)));
    }

    [Theory]
    [InlineData("Stripe", "sk_test_offline", "whsec_offline", typeof(StripePaymentGateway))]
    [InlineData("Disabled", null, "", typeof(DisabledPaymentGateway))]
    [InlineData("stripe", "sk_test_offline", " ", null)]
    [InlineData("stripe", null, "whsec_offline", null)]
    [InlineData("unsupported", "sk_test_offline", "whsec_offline", null)]
    public void Billing_requires_Stripe_credentials_and_a_webhook_secret(
        string provider, string? secretKey, string webhookSecret, Type? expectedGateway)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=LangLab_Test;Trusted_Connection=True;",
                ["Billing:Provider"] = provider,
                ["Billing:Stripe:SecretKey"] = secretKey,
                ["Billing:Stripe:WebhookSecret"] = webhookSecret
            })
            .Build();

        var services = new ServiceCollection();
        services.AddBillingModule(config);
        using var providerServices = services.BuildServiceProvider();
        var options = providerServices.GetRequiredService<IOptions<BillingOptions>>();
        if (expectedGateway is null)
        {
            Assert.Throws<OptionsValidationException>(() => options.Value);
            return;
        }
        Assert.Equal(provider, options.Value.Provider);
        var registration = Assert.Single(services, d => d.ServiceType == typeof(IPaymentGateway));
        Assert.Equal(expectedGateway, registration.ImplementationType);
        var stripeEnabled = expectedGateway == typeof(StripePaymentGateway);
        Assert.Equal(stripeEnabled, services.Any(s => s.ServiceType == typeof(IStripeEventSource)));
        Assert.Equal(stripeEnabled, services.Any(s => s.ImplementationType == typeof(WebhookReconciliationWorker)));
    }

    [Fact]
    public async Task PaymentWebhookHandler_ProcessesRealStripeLifecycleEventsByExternalIds()
    {
        const string webhookSecret = "whsec_lifecycle_test_secret";
        var now = new DateTimeOffset(2026, 12, 13, 18, 0, 0, TimeSpan.Zero);
        var clock = new FixedBillingClock(now);
        var planSync = new RecordingPlanSync();

        var dbOptions = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase($"StripeLifecycle_{Guid.NewGuid():N}")
            .Options;
        await using var db = new BillingDbContext(dbOptions);
        var repo = new BillingRepository(db);

        var userId = Guid.NewGuid();
        await repo.AddCustomerAsync(BillingCustomer.Create(userId, "stripe", BillingCustomer.PendingReference(userId), "ES", null, "Maria", "maria@langlab.local", now));
        var pendingSub = Subscription.CreatePending(userId, "pro", BillingCycle.Monthly, "stripe", "cs_test_life_1", now);
        db.Subscriptions.Add(pendingSub);
        await db.SaveChangesAsync();

        var gateway = new StripePaymentGateway(
            new SingleClientFactory(new CapturingHttpHandler("{}")),
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake", WebhookSecret = webhookSecret }
            }));

        var dispatcher = new BillingPlanDispatcher(db, planSync, clock, NullLogger<BillingPlanDispatcher>.Instance);
        var settlement = new PaymentSettlement(repo, dispatcher, clock);
        var handler = new PaymentWebhookHandler(repo, gateway, clock, settlement);
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // 1. checkout.session.completed links real cus_... and sub_..., syncs Stripe customer_details, and activates subscription
        var completedPayload = """
            {"id":"evt_stripe_1","type":"checkout.session.completed","data":{"object":{"id":"cs_test_life_1","payment_status":"paid","amount_total":999,"currency":"eur","customer":"cus_real_999","subscription":"sub_real_999","payment_intent":"pi_real_999","customer_details":{"name":"Maria Garcia","email":"maria.garcia@langlab.local","address":{"country":"DE"},"tax_ids":[{"type":"eu_vat","value":"DE123456789"}]}}}}
            """;
        var res1 = await handler.HandleAsync("stripe", completedPayload, ComputeStripeHeader(ts, completedPayload, webhookSecret));
        Assert.IsType<WebhookHandleResultDto>(res1.Value);

        var activeSub = await repo.FindSubscriptionByExternalIdAsync("stripe", "sub_real_999");
        Assert.NotNull(activeSub);
        Assert.Equal(SubscriptionStatus.Active, activeSub!.Status);
        var linkedCustomer = await repo.FindCustomerByExternalIdAsync("cus_real_999");
        Assert.NotNull(linkedCustomer);
        Assert.Equal("DE", linkedCustomer!.CountryCode);
        Assert.Equal("DE123456789", linkedCustomer.VatNumber);
        Assert.Equal("Maria Garcia", linkedCustomer.BillingName);
        Assert.Equal("pro", planSync.LastPlanCode);

        // 2. invoice.payment_failed matches sub_real_999 -> marks PastDue
        var failPayload = """
            {"id":"evt_stripe_2","type":"invoice.payment_failed","data":{"object":{"id":"in_1","subscription":"sub_real_999","customer":"cus_real_999"}}}
            """;
        await handler.HandleAsync("stripe", failPayload, ComputeStripeHeader(ts, failPayload, webhookSecret));
        Assert.Equal(SubscriptionStatus.PastDue, (await repo.FindSubscriptionByExternalIdAsync("stripe", "sub_real_999"))!.Status);

        // 3. customer.subscription.updated (cancel_at_period_end=true)
        var updatePayload = """
            {"id":"evt_stripe_3","type":"customer.subscription.updated","data":{"object":{"id":"sub_real_999","customer":"cus_real_999","status":"active","cancel_at_period_end":true}}}
            """;
        await handler.HandleAsync("stripe", updatePayload, ComputeStripeHeader(ts, updatePayload, webhookSecret));
        Assert.True((await repo.FindSubscriptionByExternalIdAsync("stripe", "sub_real_999"))!.CancelAtPeriodEnd);

        // 4. customer.subscription.deleted cancels immediately & syncs back to free
        var delPayload = """
            {"id":"evt_stripe_4","type":"customer.subscription.deleted","data":{"object":{"id":"sub_real_999","customer":"cus_real_999","status":"canceled"}}}
            """;
        await handler.HandleAsync("stripe", delPayload, ComputeStripeHeader(ts, delPayload, webhookSecret));
        Assert.Equal(SubscriptionStatus.Canceled, (await repo.FindSubscriptionByExternalIdAsync("stripe", "sub_real_999"))!.Status);
        Assert.Equal("free", planSync.LastPlanCode);

        // 5. charge.refunded matches pi_real_999 -> refunds invoice and issues credit note
        var refundPayload = """
            {"id":"evt_stripe_5","type":"charge.refunded","data":{"object":{"id":"ch_1","payment_intent":"pi_real_999","customer":"cus_real_999","amount_refunded":999,"currency":"eur","refunded":true}}}
            """;
        await handler.HandleAsync("stripe", refundPayload, ComputeStripeHeader(ts, refundPayload, webhookSecret));
        var invoices = await repo.GetInvoicesForUserAsync(userId);
        Assert.Contains(invoices, i => i.Kind == InvoiceKind.CreditNote);
        Assert.Contains(invoices, i => i.Kind == InvoiceKind.Invoice && i.Status == InvoiceStatus.Refunded);
    }

    [Fact]
    public async Task CreateCheckoutSession_UsesMinimalDashboardDrivenDefaults_AndSupportsOptionalOverrides()
    {
        var handler = new CapturingHttpHandler("""{"id":"cs_test_dash","url":"https://checkout.stripe.com/c/pay/cs_test_dash"}""");
        var factory = new SingleClientFactory(handler);

        // 1. Default minimal UX: no hardcoded payment_method_types (Stripe Dashboard controls all methods),
        // billing_address_collection=auto, locale=auto, promo codes enabled, no VAT/phone/ToS clutter
        var defaultGateway = new StripePaymentGateway(
            factory,
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions { SecretKey = "sk_test_fake" }
            }));

        await defaultGateway.CreateCheckoutSessionAsync(new PaymentGatewayCheckoutRequest(
            Guid.CreateVersion7(), Guid.NewGuid(), "test@example.com", "Buyer", "pro", "Pro",
            BillingCycle.Monthly, 999, "EUR", "UA", "http://localhost:5080/pricing/success", "http://localhost:5080/pricing/cancel", null));

        var defaultBody = handler.LastBody ?? string.Empty;
        Assert.DoesNotContain("payment_method_types", defaultBody);
        Assert.DoesNotContain("payment_method_configuration", defaultBody);
        Assert.Contains("billing_address_collection=auto", defaultBody);
        Assert.Contains("locale=auto", defaultBody);
        Assert.Contains("allow_promotion_codes=true", defaultBody);
        Assert.Contains("customer_email=test%40example.com", defaultBody);
        Assert.DoesNotContain("tax_id_collection", defaultBody);
        Assert.DoesNotContain("phone_number_collection", defaultBody);
        Assert.DoesNotContain("consent_collection", defaultBody);

        // 2. Returning customer + explicit PMC & optional Stripe Dashboard flags
        var customGateway = new StripePaymentGateway(
            factory,
            Options.Create(new BillingOptions
            {
                Provider = "Stripe",
                Stripe = new StripeGatewayOptions
                {
                    SecretKey = "sk_test_fake",
                    PaymentMethodConfigurationId = "pmc_1UktcBHVdd7C1BoEjFUL4X4Y",
                    AutomaticTaxEnabled = true,
                    TaxIdCollectionEnabled = true,
                    PhoneNumberCollectionEnabled = true,
                    RequireTermsOfServiceConsent = true
                }
            }));

        await customGateway.CreateCheckoutSessionAsync(new PaymentGatewayCheckoutRequest(
            Guid.CreateVersion7(), Guid.NewGuid(), "test@example.com", "Buyer", "pro", "Pro",
            BillingCycle.Monthly, 999, "EUR", "ES", "http://localhost:5080/pricing/success", "http://localhost:5080/pricing/cancel",
            null, ExistingExternalCustomerId: "cus_real_existing"));

        var customBody = handler.LastBody ?? string.Empty;
        Assert.Contains("customer=cus_real_existing", customBody);
        Assert.DoesNotContain("customer_email=", customBody);
        Assert.Contains("payment_method_configuration=pmc_1UktcBHVdd7C1BoEjFUL4X4Y", customBody);
        Assert.Contains("customer_update%5Baddress%5D=auto", customBody);
        Assert.Contains("customer_update%5Bname%5D=auto", customBody);
        Assert.Contains("tax_id_collection%5Benabled%5D=true", customBody);
        Assert.Contains("phone_number_collection%5Benabled%5D=true", customBody);
        Assert.Contains("consent_collection%5Bterms_of_service%5D=required", customBody);
    }

    private sealed class FixedBillingClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow => utcNow;
    }

    private sealed class RecordingPlanSync : IUserBillingPlanSync
    {
        public string? LastPlanCode { get; private set; }
        public Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default)
        {
            LastPlanCode = update.PlanCode;
            return Task.FromResult(BillingPlanResult.Applied);
        }
    }

    private static string ComputeStripeHeader(long timestamp, string payload, string secret)
    {
        var signed = $"{timestamp}.{payload}";
        var sig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signed))).ToLowerInvariant();
        return $"t={timestamp},v1={sig}";
    }

    [Fact]
    public async Task Cancellation_requires_matching_provider_confirmation_and_recovers_lost_response()
    {
        var handler = new LostConfirmationHandler();
        var gateway = new StripePaymentGateway(new SingleClientFactory(handler),
            Options.Create(new BillingOptions { Stripe = new StripeGatewayOptions { SecretKey = "test" } }));
        Assert.False(await gateway.ConfirmDeletionCancellationAsync("sub_test", "cus_other", default));
        Assert.Equal(0, handler.Deletes);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            gateway.ConfirmDeletionCancellationAsync("sub_test", "cus_test", default));
        Assert.True(await gateway.ConfirmDeletionCancellationAsync("sub_test", "cus_test", default));
        Assert.Equal(1, handler.Deletes);
    }

    private sealed class LostConfirmationHandler : HttpMessageHandler
    {
        public int Deletes { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Delete)
            {
                Deletes++;
                throw new HttpRequestException("Response lost after acceptance");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Deletes == 0
                    ? """{"id":"sub_test","customer":"cus_test","status":"active"}"""
                    : """{"id":"sub_test","customer":"cus_test","status":"canceled"}""")
            });
        }
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class CapturingHttpHandler(string responseBody, HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? LastBody { get; private set; }
        public string? LastAuthScheme { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastAuthScheme = request.Headers.Authorization?.Scheme;
            LastBody = request.Content is not null ? await request.Content.ReadAsStringAsync(cancellationToken) : null;
            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
