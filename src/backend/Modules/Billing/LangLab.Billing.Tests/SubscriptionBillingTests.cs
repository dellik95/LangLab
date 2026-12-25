using LangLab.TestFixtures;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Enums;
using System.Text.Json;
using LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;
using LangLab.Billing.Application.Features.Checkout.GetBillingStatus;
using LangLab.Billing.Application.Features.Invoices.AdminIssueRefund;
using LangLab.Billing.Application.Features.Invoices.DownloadInvoicePdf;
using LangLab.Billing.Application.Features.Invoices.GetMyInvoices;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using System.Security.Cryptography;
using System.Text;
using LangLab.Billing.Application;
using LangLab.Billing.Domain.Tax;
using LangLab.Billing.Infrastructure.Documents;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Retention;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Billing.Tests;

public sealed class SubscriptionBillingTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; } = now;
    }

    private sealed class FakePlanSync : IUserBillingPlanSync
    {
        public Dictionary<Guid, string> Plans { get; } = new();

        public Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default)
        {
            Plans[update.UserId] = update.PlanCode;
            return Task.FromResult(BillingPlanResult.Applied);
        }
    }

    private static BillingDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase($"Billing_{Guid.NewGuid():N}")
            .Options;
        var db = new BillingDbContext(opts);
        db.Database.EnsureCreated();
        return db;
    }

    [Fact]
    public void EuVatCalculator_ComputesConsumerVatAndB2bReverseCharge()
    {
        var deConsumer = EuVatCalculator.CalculateFromGrossCents(999, "DE", null);
        Assert.Equal(19m, deConsumer.VatRatePercent);
        Assert.Equal(999, deConsumer.SubtotalCents + deConsumer.VatAmountCents);
        Assert.False(deConsumer.ReverseChargeApplied);

        var deB2b = EuVatCalculator.CalculateFromGrossCents(999, "DE", "DE123456789");
        Assert.Equal(0m, deB2b.VatRatePercent);
        Assert.Equal(0, deB2b.VatAmountCents);
        Assert.True(deB2b.ReverseChargeApplied);
    }

    [Fact]
    public async Task Checkout_RequiresEuWithdrawalWaiver_ThenActivatesIssuesPdfAndHandlesRefundWithCreditNote()
    {
        await using var db = CreateDb();
        var repo = new BillingRepository(db);
        var planSync = new FakePlanSync();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 6, 16, 0, 0, TimeSpan.Zero));
        var dispatcher = new BillingPlanDispatcher(db, planSync, clock, NullLogger<BillingPlanDispatcher>.Instance);
        var settlement = new PaymentSettlement(repo, dispatcher, clock);
        var gateway = StripeFixture.Gateway();
        var createCheckoutSessionCommand = new CreateCheckoutSessionCommandHandler(repo, gateway, clock);
        var webhook = new PaymentWebhookHandler(repo, gateway, clock, settlement);
        var getMyInvoicesQuery = new GetMyInvoicesQueryHandler(repo);
        var downloadInvoicePdfQuery = new DownloadInvoicePdfQueryHandler(repo, new InvoicePdfRenderer());
        var adminIssueRefundCommand = new AdminIssueRefundCommandHandler(repo);
        var userId = Guid.NewGuid();

        // 1. Rejects checkout without EU withdrawal waiver
        var blocked = await createCheckoutSessionCommand.HandleAsync(
            userId, "student@langlab.local", "Olena",
            new CreateCheckoutRequest("pro", "monthly", "DE", null, WithdrawalWaiverAccepted: false),
            "127.0.0.0", "http://localhost:4200", "request-student");
        var failure = Assert.IsType<DomainFailure>(blocked.Value);
        var validation = Assert.IsType<ValidationFailure>(failure.Value);
        Assert.Equal(BillingErrorCodes.WithdrawalConsentRequired, validation.Code);

        // 2. Creates checkout session with waiver accepted
        var checkout = Assert.IsType<CheckoutSessionResponseDto>(
            (await createCheckoutSessionCommand.HandleAsync(
                userId, "student@langlab.local", "Olena",
                new CreateCheckoutRequest("pro", "monthly", "DE", null, WithdrawalWaiverAccepted: true),
                "127.0.0.0", "http://localhost:4200", "request-student")).Value);
        Assert.Equal(BillingProviders.Stripe, checkout.Provider);
        Assert.Equal(19m, checkout.VatBreakdown.VatRatePercent);

        var subscription = await db.Subscriptions.SingleAsync();
        Assert.Equal(SubscriptionStatus.Incomplete, subscription.Status);
        Assert.Empty(planSync.Plans);
        var completed = JsonSerializer.Serialize(new
        {
            id = "evt_checkout", type = "checkout.session.completed",
            data = new { @object = new { id = checkout.SessionId, payment_status = "paid", amount_total = 999, currency = "eur", subscription = "sub_fixture", payment_intent = "pi_fixture" } }
        });
        await webhook.HandleAsync(StripeFixture.Provider, completed, StripeFixture.Sign(completed));
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Equal("pro", planSync.Plans[userId]);

        var invoices = await getMyInvoicesQuery.HandleAsync(userId);
        var invoice = Assert.Single(invoices);
        Assert.StartsWith("LL-2026-", invoice.InvoiceNumber);
        Assert.Equal("Invoice", invoice.Kind);

        // 4. Download valid PDF
        var pdfOutcome = await downloadInvoicePdfQuery.HandleAsync(userId, invoice.Id, isAdmin: false);
        var pdf = Assert.IsType<(string FileName, byte[] PdfBytes)>(pdfOutcome.Value);
        Assert.EndsWith(".pdf", pdf.FileName);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdf.PdfBytes, 0, 8));

        var unconfirmed = await adminIssueRefundCommand.HandleAsync(invoice.Id);
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(unconfirmed.Value).Value);
        Assert.Single(await getMyInvoicesQuery.HandleAsync(userId));
        var refund = JsonSerializer.Serialize(new
        {
            id = "evt_refund", type = "charge.refunded",
            data = new { @object = new { payment_intent = "pi_fixture", amount_refunded = invoice.TotalCents, currency = invoice.Currency } }
        });
        await webhook.HandleAsync(StripeFixture.Provider, refund, StripeFixture.Sign(refund));
        var creditNote = Assert.Single(await getMyInvoicesQuery.HandleAsync(userId), x => x.Kind == "CreditNote");
        Assert.Equal("CreditNote", creditNote.Kind);
        Assert.Equal(-invoice.TotalCents, creditNote.TotalCents);
        Assert.Equal("free", planSync.Plans[userId]);

        // 6. GDPR Retention -> anonymizes PII while preserving tax numbers & amounts
        var retention = new BillingDataRetentionHandler(db);
        await retention.DeleteOrAnonymizeUserDataAsync(Guid.NewGuid(), userId, clock.UtcNow);
        var dbInvoice = await db.Invoices.FirstAsync(i => i.Id == invoice.Id);
        Assert.True(dbInvoice.IsPiiAnonymized);
        Assert.Equal(invoice.InvoiceNumber, dbInvoice.InvoiceNumber);
        Assert.Equal(invoice.TotalCents, dbInvoice.TotalCents);
    }

    [Fact]
    public void StripeWebhookSignature_VerifiesValidHmacAndRejectsTamperedPayload()
    {
        const string secret = "whsec_test_langlab_secret";
        var opts = Options.Create(new BillingOptions { Provider = "Stripe", Stripe = new StripeGatewayOptions { SecretKey = "sk_test", WebhookSecret = secret } });
        var gateway = new StripePaymentGateway(null!, opts);

        var payload = """{"id":"evt_123","type":"checkout.session.completed"}""";
        var freshTs = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var freshSig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{freshTs}.{payload}"))).ToLowerInvariant();
        var staleTs = "1733500000";
        var staleSig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{staleTs}.{payload}"))).ToLowerInvariant();

        Assert.True(gateway.VerifyWebhookSignature(payload, $"t={freshTs},v1={freshSig}"));
        Assert.False(gateway.VerifyWebhookSignature(payload + " ", $"t={freshTs},v1={freshSig}"));
        Assert.False(gateway.VerifyWebhookSignature(payload, $"t={staleTs},v1={staleSig}")); // rejects replay > 5 min old
        Assert.False(gateway.VerifyWebhookSignature(payload, "t=123,v1=deadbeef"));
    }

    [Fact]
    public async Task DisabledPaymentGateway_BlocksCheckoutAndRejectsCallbacks()
    {
        var opts = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase($"billing-disabled-{Guid.NewGuid():N}")
            .Options;
        await using var db = new BillingDbContext(opts);
        var planSync = new FakePlanSync();
        var repo = new BillingRepository(db);
        var clock = new FixedClock(DateTimeOffset.UtcNow);
        var getBillingStatusQuery = new GetBillingStatusQueryHandler(new DisabledPaymentGateway(), new TeamSalesContact("test@example.com"));
        var createCheckoutSessionCommand = new CreateCheckoutSessionCommandHandler(repo, new DisabledPaymentGateway(), clock);
        var userId = Guid.CreateVersion7();

        var status = await getBillingStatusQuery.HandleAsync();
        Assert.False(status.PaymentsEnabled);
        Assert.False(new DisabledPaymentGateway().VerifyWebhookSignature("{}", StripeFixture.Sign("{}")));

        var checkoutOutcome = await createCheckoutSessionCommand.HandleAsync(
            userId, "u@x.com", "User",
            new CreateCheckoutRequest("pro", "monthly", "DE", null, WithdrawalWaiverAccepted: true),
            "127.0.0.0", "http://localhost:4200", "request-student");
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(checkoutOutcome.Value).Value);

        Assert.Empty(planSync.Plans);
    }
}
