using LangLab.TestFixtures;
using System.Text.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Application.Features.Subscriptions.CancelMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.CreatePortalSession;
using LangLab.Billing.Application.Features.Subscriptions.GetMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.ResumeMySubscription;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Retention;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Billing.Tests;

public sealed class PaymentWebhookReconciliationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private readonly DbContextOptions<BillingDbContext> options = new DbContextOptionsBuilder<BillingDbContext>()
        .UseInMemoryDatabase($"Webhooks_{Guid.NewGuid():N}").Options;
    private readonly PlanSync sync = new();
    private readonly FixedClock clock = new();
    private readonly Guid userId = Guid.NewGuid();

    [Fact]
    public async Task IncompleteCheckout_DoesNotDisplaceAnActiveAgreement()
    {
        await SeedAsync();
        await using var db = new BillingDbContext(options);
        db.Subscriptions.Add(Subscription.CreatePending(userId, "team", BillingCycle.Monthly, StripeFixture.Provider, "cs_abandoned", Now));
        await db.SaveChangesAsync();
        var selected = await new BillingRepository(db).FindLatestSubscriptionForUserAsync(userId);
        Assert.Equal("cs_B", selected!.CheckoutSessionId);
    }

    [Fact]
    public void EffectivePlan_UsesTheHighestRemainingTierAcrossAgreements()
    {
        var state = BillingPlanState.ForUser(userId);
        Assert.Equal("team", state.Advance(Guid.NewGuid(), ["team", "pro"]));
        Assert.Equal("team", state.Advance(Guid.NewGuid(), ["pro", "team"]));
        Assert.Equal("pro", state.Advance(Guid.NewGuid(), ["pro"]));
        Assert.Equal("ultra", state.Advance(Guid.NewGuid(), ["pro", "ultra", "pro"]));
        Assert.Equal("team", state.Advance(Guid.NewGuid(), ["team", "ultra"]));
        Assert.Equal("free", state.Advance(Guid.NewGuid(), []));
        Assert.Equal(6, state.Revision);
        Assert.True(BillingPlanState.GrantsAccess(SubscriptionStatus.PastDue, Now.AddMinutes(1), Now));
        Assert.False(BillingPlanState.GrantsAccess(SubscriptionStatus.PastDue, Now, Now));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("partial")]
    [InlineData("missing-amount")]
    [InlineData("wrong-currency")]
    [InlineData("conflicting-references")]
    [InlineData("wrong-customer")]
    [InlineData("wrong-case")]
    [InlineData("inconsistent-total")]
    [InlineData("partial-flag")]
    public async Task UnverifiedRefund_PreservesBothInvoicesAndAccess(string scenario)
    {
        await SeedAsync();
        object charge = scenario switch
        {
            "unknown" => new { customer = "cus_1", payment_intent = "pi_unknown", amount_refunded = 999, currency = "eur" },
            "partial" => new { payment_intent = "pi_B", amount_refunded = 1, currency = "eur" },
            "missing-amount" => new { payment_intent = "pi_B", currency = "eur" },
            "wrong-currency" => new { payment_intent = "pi_B", amount_refunded = 999, currency = "usd" },
            "conflicting-references" => new { payment_intent = "pi_A", invoice = "pi_B", amount_refunded = 999, currency = "eur" },
            "wrong-customer" => new { customer = "cus_other", payment_intent = "pi_A", amount_refunded = 999, currency = "eur" },
            "wrong-case" => new { payment_intent = "pi_b", amount_refunded = 999, currency = "eur" },
            "inconsistent-total" => new { payment_intent = "pi_B", amount = 1099, amount_refunded = 999, currency = "eur" },
            "partial-flag" => new { payment_intent = "pi_B", refunded = false, amount_refunded = 999, currency = "eur" },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };

        var first = await SendAsync("evt_1", "charge.refunded", charge);
        var second = await SendAsync("evt_2", "charge.refunded", charge);

        await using var db = new BillingDbContext(options);
        Assert.Equal(2, await db.Invoices.CountAsync());
        Assert.All(await db.Invoices.ToListAsync(), x => Assert.Equal(InvoiceStatus.Paid, x.Status));
        Assert.All(await db.Subscriptions.ToListAsync(), x => Assert.Equal(SubscriptionStatus.Active, x.Status));
        Assert.Equal("PendingReconciliation", first.Status);
        Assert.Equal(first.Status, second.Status);
        Assert.Equal(2, await db.WebhookEvents.CountAsync(e => e.Status == "PendingReconciliation"));
        Assert.Empty(sync.Calls);
    }

    [Fact]
    public async Task Partial_refunds_apply_only_the_new_delta_and_preserve_access_until_full_refund()
    {
        await SeedAsync();
        object Charge(int amount) => new { payment_intent = "pi_A", amount = 999, amount_refunded = amount,
            currency = "eur", refunded = amount == 999 };
        foreach (var total in new[] { 200, 200, 100, 550 })
            Assert.Equal("Processed", (await SendAsync(Guid.NewGuid().ToString(), "charge.refunded", Charge(total))).Status);
        Assert.Empty(sync.Calls);
        await using var db = new BillingDbContext(options);
        Assert.Equal(550, (await db.Invoices.AsNoTracking().SingleAsync(i => i.InvoiceNumber == "A")).RefundedCents);
        Assert.Equal("Processed", (await SendAsync("final", "charge.refunded", Charge(999))).Status);
        var credits = await db.Invoices.Where(i => i.Kind == InvoiceKind.CreditNote).ToListAsync();
        Assert.Equal([-449, -350, -200], credits.Select(c => c.TotalCents).Order());
        Assert.Equal(-173, credits.Sum(i => i.VatAmountCents));
        Assert.Equal(-826, credits.Sum(i => i.SubtotalCents));
        Assert.Single(sync.Calls);
    }

    [Fact]
    public async Task FullRefund_DifferentEventIdsForSamePayment_CreateOneCreditNote()
    {
        await SeedAsync();
        var charge = new { customer = "cus_1", payment_intent = "pi_A", amount_refunded = 999, currency = "eur" };
        Assert.Equal("Processed", (await SendAsync("evt_1", "charge.refunded", charge)).Status);
        Assert.True((await SendAsync("evt_1", "charge.refunded", charge)).AlreadyProcessed);
        Assert.Equal("Processed", (await SendAsync("evt_2", "charge.refunded", charge)).Status);

        await using var db = new BillingDbContext(options);
        var original = await db.Invoices.SingleAsync(i => i.InvoiceNumber == "A");
        var credit = await db.Invoices.SingleAsync(i => i.Kind == InvoiceKind.CreditNote);
        Assert.Equal(InvoiceStatus.Refunded, original.Status);
        Assert.Equal(original.Id, credit.RelatedInvoiceId);
        Assert.Equal(-999, credit.TotalCents);
        Assert.Equal(InvoiceStatus.Paid, (await db.Invoices.SingleAsync(i => i.InvoiceNumber == "B")).Status);
        Assert.Equal(2, await db.WebhookEvents.CountAsync());
        Assert.Equal(["pro"], sync.Calls);
    }

    [Fact]
    public async Task Retention_OnlyPurgesCompletedReceipts()
    {
        await SeedAsync();
        await SendAsync("evt_unknown", "customer.subscription.deleted", new { id = "sub_unknown" });
        await SendAsync("evt_cancel", "customer.subscription.deleted", new { id = "sub_A" });
        Assert.Equal(["pro"], sync.Calls);
        sync.ShouldFail = true;
        var result = await SendAsync("evt_cancel_b", "customer.subscription.deleted", new { id = "sub_B" });
        Assert.Equal("PendingPlanSync", result.Status);
        await using var db = new BillingDbContext(options);
        await new BillingDataRetentionHandler(db).PurgeExpiredDataAsync(new(), Now.AddDays(181));
        var statuses = await db.WebhookEvents.AsNoTracking().OrderBy(e => e.Status).Select(e => e.Status).ToListAsync();
        Assert.Equal(["PendingPlanSync", "PendingReconciliation"], statuses);
    }

    [Theory]
    [InlineData("unrelated-invoice")]
    [InlineData("amount-mismatch")]
    [InlineData("currency-mismatch")]
    [InlineData("incomplete-lines")]
    [InlineData("invalid-period")]
    [InlineData("already-renewed")]
    public async Task InitialInvoice_RequiresOriginalPaymentAndCannotRewriteRenewal(string scenario)
    {
        await SeedAsync(pendingOnly: true);
        await SendAsync("evt_checkout", "checkout.session.completed", new
        {
            id = "cs_A", payment_status = "paid", amount_total = 999, currency = "eur",
            subscription = "sub_A", customer = "cus_1", invoice = "in_A"
        });
        var start = Now.AddSeconds(-4);
        var end = start.AddMonths(1);
        var renewed = scenario == "already-renewed";
        if (renewed)
            await SendAsync("evt_cycle", "invoice.paid", new
            {
                subscription = "sub_A",
                lines = new { data = new[] { new { period = new { end = Now.AddMonths(2).ToUnixTimeSeconds() } } } }
            });

        var result = await SendAsync("evt_initial", "invoice.paid", new
        {
            id = scenario == "unrelated-invoice" ? "in_other" : "in_A",
            billing_reason = "subscription_create", currency = scenario == "currency-mismatch" ? "usd" : "eur",
            amount_paid = scenario == "amount-mismatch" ? 1 : 999, subscription = "sub_A", customer = "cus_1",
            lines = new
            {
                has_more = scenario == "incomplete-lines",
                data = new[] { new { period = new
                {
                    start = (scenario == "invalid-period" ? end : start).ToUnixTimeSeconds(), end = end.ToUnixTimeSeconds()
                } } }
            }
        });

        Assert.Equal(BillingWebhookEvent.PendingReconciliation, result.Status);
        await using var db = new BillingDbContext(options);
        var sub = await db.Subscriptions.SingleAsync();
        Assert.Equal(renewed ? Now.AddMonths(1) : Now, sub.CurrentPeriodStartUtc);
        Assert.Equal(renewed ? Now.AddMonths(2) : Now.AddMonths(1), sub.CurrentPeriodEndUtc);
        Assert.Equal(renewed ? 2 : 1, sync.Calls.Count);
    }

    [Fact]
    public async Task InvoicePayment_OnlyAdvancesAConfirmedPeriodAndHonorsScheduledCancellation()
    {
        await SeedAsync();
        var next = Now.AddMonths(2);
        static object Invoice(DateTimeOffset end) => new
        {
            subscription = "sub_A",
            lines = new { data = new[] { new { period = new { end = end.ToUnixTimeSeconds() } } } }
        };
        await SendAsync("evt_failed", "invoice.payment_failed", new { subscription = "sub_A" });
        Assert.Equal("PendingReconciliation", (await SendAsync("evt_old", "invoice.paid", Invoice(Now.AddDays(-1)))).Status);
        Assert.Equal("Processed", (await SendAsync("evt_new", "invoice.paid", Invoice(next))).Status);
        await SendAsync("evt_stop", "customer.subscription.updated", new { id = "sub_A", status = "active", cancel_at_period_end = true });
        Assert.Equal("PendingReconciliation", (await SendAsync("evt_future", "invoice.paid", Invoice(next.AddMonths(1)))).Status);
        await using var db = new BillingDbContext(options);
        var sub = await db.Subscriptions.SingleAsync(x => x.ExternalSubscriptionId == "sub_A");
        Assert.True(sub.CancelAtPeriodEnd);
        Assert.Equal(next, sub.CurrentPeriodEndUtc);
        Assert.Equal(SubscriptionStatus.Active, sub.Status);
        Assert.Equal(["pro"], sync.Calls);
    }

    [Theory]
    [InlineData("customer.subscription.deleted")]
    [InlineData("customer.subscription.updated")]
    [InlineData("invoice.paid")]
    [InlineData("invoice.payment_failed")]
    public async Task UnknownSubscription_NeverUsesCustomerOrMetadata(string type)
    {
        await SeedAsync();
        var data = new { id = "sub_unknown", subscription = "sub_unknown", customer = "cus_1",
            metadata = new { userId }, status = "canceled" };
        var result = await SendAsync("evt_1", type, data);

        await using var db = new BillingDbContext(options);
        Assert.All(await db.Subscriptions.ToListAsync(), x => Assert.Equal(SubscriptionStatus.Active, x.Status));
        Assert.Empty(sync.Calls);
        Assert.Equal("PendingReconciliation", result.Status);
    }

    [Theory]
    [InlineData("invoice.paid")]
    [InlineData("invoice.payment_failed")]
    [InlineData("customer.subscription.updated")]
    [InlineData("checkout.session.completed")]
    public async Task LateEvent_CannotReopenCanceledAgreement(string type)
    {
        await SeedAsync();
        await SendAsync("evt_cancel", "customer.subscription.deleted", new { id = "sub_A" });
        sync.Calls.Clear();
        var data = new { id = type == "checkout.session.completed" ? "cs_A" : "sub_A", subscription = "sub_A", status = "active" };
        var result = await SendAsync("evt_late", type, data);

        await using var db = new BillingDbContext(options);
        Assert.Equal(SubscriptionStatus.Canceled, (await db.Subscriptions.SingleAsync(x => x.CheckoutSessionId == "cs_A")).Status);
        Assert.Equal(2, await db.Invoices.CountAsync());
        Assert.Empty(sync.Calls);
        Assert.Equal("PendingReconciliation", result.Status);
    }

    [Fact]
    public async Task InvoiceBeforeCheckout_SameSignedBodyCanBeReconciledOnce()
    {
        await SeedAsync(pendingOnly: true);
        var data = new { id = "in_1", parent = new { subscription_details = new { subscription = "sub_A" } }, customer = "cus_1" };
        var first = await SendAsync("evt_paid", "invoice.paid", data);
        Assert.Equal("PendingReconciliation", first.Status);
        Assert.Empty(sync.Calls);
        await SendAsync("evt_checkout", "checkout.session.completed", Checkout);
        Assert.Equal("Processed", (await SendAsync("evt_paid", "invoice.paid", data)).Status);
        Assert.True((await SendAsync("evt_paid", "invoice.paid", data)).AlreadyProcessed);

        await using var db = new BillingDbContext(options);
        Assert.Equal(1, await db.Invoices.CountAsync());
        Assert.Equal(2, await db.WebhookEvents.CountAsync(x => x.Status == "Processed"));
        Assert.Equal(SubscriptionStatus.Active, (await db.Subscriptions.SingleAsync()).Status);
    }

    [Fact]
    public async Task ChangedPayloadForPendingEvent_CannotReplaceTheOriginal()
    {
        await SeedAsync();
        await SendAsync("evt_1", "customer.subscription.deleted", new { id = "sub_unknown" });
        var result = await HandleAsync("evt_1", "customer.subscription.deleted", new { id = "sub_B" });
        var failure = Assert.IsType<DomainFailure>(result.Value);
        Assert.IsType<ConflictFailure>(failure.Value);
        await using var db = new BillingDbContext(options);
        Assert.Equal("PendingReconciliation", (await db.WebhookEvents.SingleAsync()).Status);
        Assert.Empty(sync.Calls);
    }

    [Fact]
    public async Task CheckoutConfirmation_RequiresCurrentUserAndExactEffectiveSession()
    {
        await SeedAsync();
        await using var db = new BillingDbContext(options);
        var query = new GetMySubscriptionQueryHandler(new BillingRepository(db));

        var current = await query.HandleAsync(userId);
        Assert.NotNull(current);
        Assert.Equal(current, await query.HandleAsync(userId, checkoutSessionId: "cs_B"));
        Assert.Null(await query.HandleAsync(userId, checkoutSessionId: "cs_A"));
        Assert.Null(await query.HandleAsync(userId, checkoutSessionId: "cs_b"));
        Assert.Null(await query.HandleAsync(userId, checkoutSessionId: ""));
        Assert.Null(await query.HandleAsync(Guid.NewGuid(), checkoutSessionId: "cs_B"));
    }

    [Fact]
    public async Task SyncFailure_RedeliveryOnlyRetriesPlanDelivery()
    {
        await SeedAsync(pendingOnly: true);
        sync.ShouldFail = true;
        var first = await SendAsync("evt_checkout", "checkout.session.completed", Checkout);
        Assert.Equal("PendingPlanSync", first.Status);
        await using (var afterCommit = new BillingDbContext(options))
        {
            Assert.Equal(1, await afterCommit.Invoices.CountAsync());
            Assert.Equal("PendingPlanSync", (await afterCommit.WebhookEvents.SingleAsync()).Status);
            var message = await afterCommit.OutboxMessages.SingleAsync();
            Assert.Equal(1, message.RetryCount);
            Assert.Null(message.ProcessedAtUtc);
            var query = new GetMySubscriptionQueryHandler(new BillingRepository(afterCommit));
            Assert.True((await query.HandleAsync(userId, checkoutSessionId: "cs_A"))!.PlanSyncPending);
        }
        sync.ShouldFail = false;
        Assert.Equal("PendingPlanSync", (await SendAsync("evt_checkout", "checkout.session.completed", Checkout)).Status);
        clock.UtcNow = Now.AddMinutes(1);
        Assert.Equal("Processed", (await SendAsync("evt_checkout", "checkout.session.completed", Checkout)).Status);
        Assert.True((await SendAsync("evt_checkout", "checkout.session.completed", Checkout)).AlreadyProcessed);
        await using var db = new BillingDbContext(options);
        Assert.Equal(1, await db.Invoices.CountAsync());
        Assert.Equal("Processed", (await db.WebhookEvents.SingleAsync()).Status);
        Assert.Equal(["pro", "pro"], sync.Calls);
        Assert.NotNull((await db.OutboxMessages.SingleAsync()).ProcessedAtUtc);
        Assert.False(await new BillingRepository(db).IsPlanSyncPendingAsync(userId, default));
    }

    [Fact]
    public async Task Delayed_checkout_waits_for_signed_success_and_uses_the_discounted_amount_once()
    {
        await SeedAsync(pendingOnly: true);
        object Session(string status) => new
        {
            id = "cs_A", subscription = "sub_A", customer = "cus_1", invoice = "in_A",
            payment_status = status, amount_total = 725, currency = "eur"
        };
        Assert.Equal("Processed", (await SendAsync("evt_wait", "checkout.session.completed", Session("unpaid"))).Status);
        await using var db = new BillingDbContext(options);
        Assert.Equal(SubscriptionStatus.Incomplete, (await db.Subscriptions.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(await db.Invoices.ToListAsync());
        Assert.Empty(sync.Calls);

        const string succeeded = "checkout.session.async_payment_succeeded";
        await SendAsync("evt_success", succeeded, Session("paid"));
        await SendAsync("evt_retry", succeeded, Session("paid"));
        Assert.Equal(SubscriptionStatus.Active, (await db.Subscriptions.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(725, (await db.Invoices.SingleAsync()).TotalCents);
        Assert.Single(sync.Calls);
    }

    [Theory]
    [InlineData(null, 999, "eur", "cus_1")]
    [InlineData("no_payment_required", 999, "eur", "cus_1")]
    [InlineData("paid", null, "eur", "cus_1")]
    [InlineData("paid", -1, "eur", "cus_1")]
    [InlineData("paid", 999, "usd", "cus_1")]
    [InlineData("paid", 999, "eur", "cus_other")]
    public async Task Unverified_checkout_does_not_grant_access(string? status, int? total, string currency, string customer)
    {
        await SeedAsync(pendingOnly: true);
        var result = await SendAsync("evt_unverified", "checkout.session.completed", new
        {
            id = "cs_A", subscription = "sub_A", customer, invoice = "in_A",
            payment_status = status, amount_total = total, currency
        });
        Assert.Equal("PendingReconciliation", result.Status);
        await using var db = new BillingDbContext(options);
        Assert.Equal(SubscriptionStatus.Incomplete, (await db.Subscriptions.SingleAsync()).Status);
        Assert.Empty(await db.Invoices.ToListAsync());
        Assert.Empty(sync.Calls);
    }

    [Fact]
    public async Task Internal_ids_alone_do_not_authorize_a_refund_or_subscription_change()
    {
        await SeedAsync();
        await using var db = new BillingDbContext(options);
        var invoice = await db.Invoices.AsNoTracking().SingleAsync(x => x.InvoiceNumber == "A");
        var refund = await SendAsync("evt_local_refund", "charge.refunded", new
        {
            invoiceId = invoice.Id, amount_refunded = invoice.TotalCents, currency = invoice.Currency
        });
        var deletion = await SendAsync("evt_local_delete", "customer.subscription.deleted",
            new { subscriptionId = invoice.SubscriptionId });
        Assert.Equal("PendingReconciliation", refund.Status);
        Assert.Equal("PendingReconciliation", deletion.Status);
        Assert.All(await db.Invoices.ToListAsync(), x => Assert.Equal(InvoiceStatus.Paid, x.Status));
        Assert.All(await db.Subscriptions.ToListAsync(), x => Assert.Equal(SubscriptionStatus.Active, x.Status));
        Assert.Empty(sync.Calls);
    }

    private static readonly object Checkout = new { id = "cs_A", payment_status = "paid", amount_total = 999, currency = "eur", subscription = "sub_A", customer = "cus_1", payment_intent = "pi_A" };

    private async Task SeedAsync(bool pendingOnly = false)
    {
        await using var db = new BillingDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Customers.Add(BillingCustomer.Create(userId, StripeFixture.Provider, "cus_1", "ES", null, "Test", "test@example.org", Now));
        foreach (var key in pendingOnly ? new[] { "A" } : ["A", "B"])
        {
            var start = Now.AddDays(key == "A" ? -2 : -1);
            var sub = Subscription.CreatePending(userId, "pro", BillingCycle.Monthly, StripeFixture.Provider, $"cs_{key}", start);
            db.Subscriptions.Add(sub);
            if (pendingOnly) continue;
            sub.Activate($"sub_{key}", start, start.AddMonths(1), start);
            db.Invoices.Add(Invoice.CreatePaidInvoice(key, userId, sub.Id, "pro", 826, 21, 173, 999,
                "ES", "Test", "test@example.org", null, $"pi_{key}", start));
        }
        await db.SaveChangesAsync();
    }

    private async Task<WebhookHandleResultDto> SendAsync(string id, string type, object data) =>
        Assert.IsType<WebhookHandleResultDto>((await HandleAsync(id, type, data)).Value);

    private async Task<Outcome<WebhookHandleResultDto>> HandleAsync(string id, string type, object data)
    {
        await using var db = new BillingDbContext(options);
        var repository = new BillingRepository(db);
        var handler = new PaymentWebhookHandler(repository, StripeFixture.Gateway(), clock,
            new PaymentSettlement(repository, new BillingPlanDispatcher(db, sync, clock, NullLogger<BillingPlanDispatcher>.Instance), clock));
        var payload = JsonSerializer.Serialize(new { id, type, data = new { @object = data } });
        return await handler.HandleAsync(StripeFixture.Provider, payload, StripeFixture.Sign(payload));
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = Now;
    }

    private sealed class PlanSync : IUserBillingPlanSync
    {
        public List<string> Calls { get; } = [];
        public bool ShouldFail { get; set; }
        public Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default)
        {
            Calls.Add(update.PlanCode);
            return ShouldFail ? Task.FromException<BillingPlanResult>(new TimeoutException()) : Task.FromResult(BillingPlanResult.Applied);
        }
    }
}
