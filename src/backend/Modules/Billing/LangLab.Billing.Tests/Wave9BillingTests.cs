using LangLab.Billing.Application.Checkout;
using LangLab.Billing.Application.Invoices;
using LangLab.Billing.Application.Payments;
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

public sealed class Wave9BillingTests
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
        var repo = new EfBillingRepository(db);
        var planSync = new FakePlanSync();
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 6, 16, 0, 0, TimeSpan.Zero));
        var dispatcher = new BillingPlanDispatcher(db, planSync, clock, NullLogger<BillingPlanDispatcher>.Instance);
        var settlement = new PaymentSettlement(repo, dispatcher, clock);
        var createCheckoutSessionCommand = new CreateCheckoutSessionCommandHandler(repo, new DevPaymentGateway(), clock);
        var completeDevCheckoutCommand = new CompleteDevCheckoutCommandHandler(repo, new DevPaymentGateway(), settlement);
        var getMyInvoicesQuery = new GetMyInvoicesQueryHandler(repo);
        var downloadInvoicePdfQuery = new DownloadInvoicePdfQueryHandler(repo, new InvoicePdfRenderer());
        var adminIssueRefundCommand = new AdminIssueRefundCommandHandler(repo, settlement);
        var userId = Guid.NewGuid();

        // 1. Rejects checkout without EU withdrawal waiver
        var blocked = await createCheckoutSessionCommand.HandleAsync(
            userId, "student@langlab.local", "Olena",
            new CreateCheckoutRequest("premium", "monthly", "DE", null, WithdrawalWaiverAccepted: false),
            "127.0.0.0", "http://localhost:4200");
        var failure = Assert.IsType<DomainFailure>(blocked.Value);
        var validation = Assert.IsType<ValidationFailure>(failure.Value);
        Assert.Equal(BillingErrorCodes.WithdrawalConsentRequired, validation.Code);

        // 2. Creates checkout session with waiver accepted
        var checkout = Assert.IsType<CheckoutSessionResponseDto>(
            (await createCheckoutSessionCommand.HandleAsync(
                userId, "student@langlab.local", "Olena",
                new CreateCheckoutRequest("premium", "monthly", "DE", null, WithdrawalWaiverAccepted: true),
                "127.0.0.0", "http://localhost:4200")).Value);
        Assert.True(checkout.IsDevMode);
        Assert.Equal(19m, checkout.VatBreakdown.VatRatePercent);

        // 3. Complete dev checkout -> activates subscription, syncs user plan to premium, issues invoice
        var sub = Assert.IsType<SubscriptionDto>((await completeDevCheckoutCommand.HandleAsync(userId, checkout.SessionId)).Value);
        Assert.Equal("Active", sub.Status);
        Assert.Equal("premium", planSync.Plans[userId]);

        var invoices = await getMyInvoicesQuery.HandleAsync(userId);
        var invoice = Assert.Single(invoices);
        Assert.StartsWith("LL-2026-", invoice.InvoiceNumber);
        Assert.Equal("Invoice", invoice.Kind);

        // 4. Download valid PDF
        var pdfOutcome = await downloadInvoicePdfQuery.HandleAsync(userId, invoice.Id, isAdmin: false);
        var pdf = Assert.IsType<(string FileName, byte[] PdfBytes)>(pdfOutcome.Value);
        Assert.EndsWith(".pdf", pdf.FileName);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdf.PdfBytes, 0, 8));

        // 5. Admin Refund -> revokes plan to free and issues CreditNote
        var creditNote = Assert.IsType<InvoiceDto>((await adminIssueRefundCommand.HandleAsync(invoice.Id)).Value);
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
    public async Task DisabledPaymentGateway_BlocksCheckoutAndDevUpgradeByDefault()
    {
        var opts = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase($"billing-disabled-{Guid.NewGuid():N}")
            .Options;
        await using var db = new BillingDbContext(opts);
        var planSync = new FakePlanSync();
        var repo = new EfBillingRepository(db);
        var clock = new FixedClock(DateTimeOffset.UtcNow);
        var getBillingStatusQuery = new GetBillingStatusQueryHandler(new DisabledPaymentGateway());
        var createCheckoutSessionCommand = new CreateCheckoutSessionCommandHandler(repo, new DisabledPaymentGateway(), clock);
        var dispatcher = new BillingPlanDispatcher(db, planSync, clock, NullLogger<BillingPlanDispatcher>.Instance);
        var completeDevCheckoutCommand = new CompleteDevCheckoutCommandHandler(repo, new DisabledPaymentGateway(), new PaymentSettlement(repo, dispatcher, clock));
        var userId = Guid.CreateVersion7();

        var status = await getBillingStatusQuery.HandleAsync();
        Assert.False(status.PaymentsEnabled);
        Assert.False(status.IsDevMode);

        var checkoutOutcome = await createCheckoutSessionCommand.HandleAsync(
            userId, "u@x.com", "User",
            new CreateCheckoutRequest("premium", "monthly", "DE", null, WithdrawalWaiverAccepted: true),
            "127.0.0.0", "http://localhost:4200");
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(checkoutOutcome.Value).Value);

        var devCompleteOutcome = await completeDevCheckoutCommand.HandleAsync(userId, "cs_dev_fake");
        Assert.IsType<ForbiddenFailure>(Assert.IsType<DomainFailure>(devCompleteOutcome.Value).Value);
        Assert.Empty(planSync.Plans);
    }
}
