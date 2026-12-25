using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Outbox;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;
using LangLab.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class BillingWebhookSqlTests
{
    private const string CheckoutCompleted = "checkout.session.completed";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InitialInvoice_ConfirmsStripePeriodOnceDespiteCheckoutDelay(bool invoiceFirst)
    {
        var catalog = invoiceFirst ? "InitialInvoiceFirst" : "DelayedCheckout";
        const string session = "cs_initial";
        const string subscription = "sub_initial";
        const string invoice = "in_initial";
        var start = clock.UtcNow;
        var end = start.AddMonths(1);
        var paid = new
        {
            id = "evt_initial_paid", type = "invoice.paid", data = new { @object = new
            {
                id = invoice, billing_reason = "subscription_create", amount_paid = 999, currency = "eur",
                parent = new { subscription_details = new { subscription } },
                lines = new { data = new[] { new { period = new { start = start.ToUnixTimeSeconds(), end = end.ToUnixTimeSeconds() } } } }
            } }
        };
        var payload = JsonSerializer.Serialize(paid);
        using var stripe = new StripeRequests((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(paid) }));
        await using var db = database.Open(catalog: catalog);
        await db.Database.MigrateAsync();
        db.Subscriptions.Add(Subscription.CreatePending(Guid.NewGuid(), "pro", BillingCycle.Monthly, StripeFixture.Provider, session, start));
        await db.SaveChangesAsync();
        await using var services = ReconciliationServices(catalog, StripeFixture.Gateway(stripe));
        if (invoiceFirst)
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, (await ReceiveSignedAsync(services, payload)).Status);

        clock.UtcNow = start.AddSeconds(4).AddMilliseconds(183);
        var checkout = JsonSerializer.Serialize(new
        {
            id = "evt_initial_checkout", type = CheckoutCompleted, data = new { @object = new
            {
                id = session, subscription, invoice, amount_total = 999, currency = "eur", payment_status = "paid"
            } }
        });
        Assert.Equal(BillingWebhookEvent.Processed, (await ReceiveSignedAsync(services, checkout)).Status);
        if (invoiceFirst)
        {
            clock.UtcNow = start.AddMinutes(1);
            Assert.Equal(1, await services.GetRequiredService<WebhookReconciliationWorker>().RunOnceAsync(default));
        }
        else
        {
            Assert.Equal(BillingWebhookEvent.Processed, (await ReceiveSignedAsync(services, payload)).Status);
        }

        Assert.True((await ReceiveSignedAsync(services, payload)).AlreadyProcessed);
        var saved = await db.Subscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(start, saved.CurrentPeriodStartUtc);
        Assert.Equal(end, saved.CurrentPeriodEndUtc);
        Assert.Equal(2, await db.WebhookEvents.CountAsync(e => e.Status == BillingWebhookEvent.Processed));
        Assert.Equal(invoice, (await db.Invoices.SingleAsync()).ExternalPaymentId);
        Assert.Equal(1, (await db.PlanStates.SingleAsync()).Revision);
        Assert.Equal(["pro"], sync.Plans);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EarlierInvoice_IsAppliedOnceWhenCheckoutBindsTheSubscription(bool fromPreviousSchema)
    {
        var catalog = fromPreviousSchema ? "EarlierInvoiceUpgrade" : "EarlierInvoice";
        const string id = "evt_invoice";
        const string type = "invoice.paid";
        const string subscription = "sub_invoice";
        const string session = "cs_invoice";
        var periodEnd = clock.UtcNow.AddMonths(2);
        var invoice = new
        {
            id, type, data = new { @object = new
            {
                id = "in_renewal", subscription,
                lines = new { data = new[] { new { period = new { end = periodEnd.ToUnixTimeSeconds() } } } }
            } }
        };
        var payload = JsonSerializer.Serialize(invoice);
        var calls = 0;
        using var stripe = new StripeRequests((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(invoice) });
        });
        await using var db = database.Open(catalog: catalog);
        if (fromPreviousSchema)
        {
            await db.GetService<IMigrator>().MigrateAsync(PreviousCheckoutMigration);
            var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
            await InsertHistoricalReceiptAsync(db, BillingWebhookEvent.Create(StripeFixture.Provider, id, type, hash, clock.UtcNow));
        }
        await db.Database.MigrateAsync();
        await using var services = ReconciliationServices(catalog, StripeFixture.Gateway(stripe));
        if (!fromPreviousSchema)
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, (await ReceiveSignedAsync(services, payload)).Status);

        var pending = await db.WebhookEvents.AsNoTracking().SingleAsync();
        Assert.Equal(fromPreviousSchema, pending.SignedObjectHash is null);
        Assert.Equal(fromPreviousSchema, pending.NextReconciliationAtUtc is null);
        var worker = services.GetRequiredService<WebhookReconciliationWorker>();
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(0, await worker.RunOnceAsync(default));
        Assert.Empty(sync.Plans);
        var retryAt = (await db.WebhookEvents.AsNoTracking().SingleAsync()).NextReconciliationAtUtc;
        Assert.True(retryAt > clock.UtcNow);
        db.Subscriptions.Add(Subscription.CreatePending(Guid.NewGuid(), "pro", BillingCycle.Monthly, StripeFixture.Provider, session, clock.UtcNow));
        await db.SaveChangesAsync();
        var completed = JsonSerializer.Serialize(new
        {
            id = "evt_checkout", type = CheckoutCompleted, data = new { @object = new
            {
                id = session, subscription, invoice = "in_first", amount_total = 999, currency = "eur", payment_status = "paid"
            } }
        });
        Assert.Equal(BillingWebhookEvent.Processed, (await ReceiveSignedAsync(services, completed)).Status);
        clock.UtcNow = retryAt.Value;
        Assert.Equal(1, await worker.RunOnceAsync(default));
        Assert.True((await ReceiveSignedAsync(services, payload)).AlreadyProcessed);
        Assert.Equal(0, await worker.RunOnceAsync(default));
        Assert.Equal(2, calls);
        Assert.Equal(periodEnd, (await db.Subscriptions.AsNoTracking().SingleAsync()).CurrentPeriodEndUtc);
        Assert.Equal(2, (await db.PlanStates.SingleAsync()).Revision);
        Assert.Equal(2, await db.WebhookEvents.CountAsync(e => e.Status == BillingWebhookEvent.Processed));
    }

    [Fact]
    public async Task Reconciliation_RecoversOutOfOrderCheckoutAcrossRestart_AfterTransientStripeFailure()
    {
        const string catalog = "RetryReconciliation";
        const string id = "evt_late";
        const string session = "cs_late";
        var user = Guid.NewGuid();
        var original = new
        {
            id = session, payment_status = "paid", amount_total = 999, currency = "eur",
            subscription = "sub_late", invoice = "in_late"
        };
        var body = JsonSerializer.Serialize(new { id, type = CheckoutCompleted, data = new { @object = original } });
        var calls = 0;
        var urls = new List<string>();
        var competingRuns = new List<int>();
        using var stripe = new StripeRequests(async (request, ct) =>
        {
            calls++;
            urls.Add($"{request.Method} {request.RequestUri} {request.Headers.Authorization?.Scheme}");
            if (calls == 1) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (calls == 2)
            {
                await using var other = ReconciliationServices(catalog, StripeFixture.Gateway());
                competingRuns.Add(await other.GetRequiredService<WebhookReconciliationWorker>().RunOnceAsync(ct));
            }
            // Same signed object with a different property order and a changed envelope.
            var data = new { @object = new
            {
                invoice = "in_late", id = session, subscription = "sub_late",
                currency = "eur", amount_total = 999, payment_status = "paid"
            } };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id, type = CheckoutCompleted, pending_webhooks = 0, data })
            };
        });

        await using var db = database.Open(catalog: catalog);
        await db.Database.MigrateAsync();
        var gateway = StripeFixture.Gateway(stripe);
        await using (var first = ReconciliationServices(catalog, gateway))
        {
            var pending = await ReceiveSignedAsync(first, body);
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, pending.Status);
            var worker = first.GetRequiredService<WebhookReconciliationWorker>();
            Assert.Equal(0, await worker.RunOnceAsync(default));
            Assert.Equal(0, calls);
            clock.UtcNow = (await db.WebhookEvents.AsNoTracking().SingleAsync()).NextReconciliationAtUtc!.Value;
            Assert.Equal(0, await worker.RunOnceAsync(default));
            Assert.Equal(1, calls);
        }
        var deferred = await db.WebhookEvents.AsNoTracking().SingleAsync();
        Assert.Equal(1, deferred.ReconciliationAttempts);
        Assert.True(deferred.NextReconciliationAtUtc > clock.UtcNow);
        Assert.False(deferred.RequiresReview);
        Assert.NotNull(deferred.SignedObjectHash);
        db.Subscriptions.Add(Subscription.CreatePending(user, "pro", BillingCycle.Monthly, StripeFixture.Provider, session, clock.UtcNow));
        await db.SaveChangesAsync();

        await using var restarted = ReconciliationServices(catalog, gateway);
        var retry = restarted.GetRequiredService<WebhookReconciliationWorker>();
        Assert.Equal(0, await retry.RunOnceAsync(default));
        Assert.Equal(1, calls);
        clock.UtcNow = deferred.NextReconciliationAtUtc.Value;
        Assert.Equal(1, await retry.RunOnceAsync(default));
        Assert.Equal(0, await retry.RunOnceAsync(default));
        Assert.True((await ReceiveSignedAsync(restarted, body)).AlreadyProcessed);
        Assert.Equal([0], competingRuns);
        Assert.Equal(2, calls);
        Assert.All(urls, url => Assert.Equal("GET https://api.stripe.com/v1/events/evt_late Bearer", url));
        var processed = await db.WebhookEvents.AsNoTracking().SingleAsync();
        Assert.Equal(deferred.Id, processed.Id);
        Assert.Equal(BillingWebhookEvent.Processed, processed.Status);
        Assert.Equal(2, processed.ReconciliationAttempts);
        Assert.Null(processed.NextReconciliationAtUtc);
        Assert.False(processed.RequiresReview);
        Assert.Single(await db.Invoices.ToListAsync());
        Assert.Equal(["pro"], sync.Plans);
        Assert.Equal(1, (await db.PlanStates.SingleAsync()).Revision);
    }

    [Fact]
    public async Task Reconciliation_UnknownOrModifiedStripeEvent_RequiresReviewWithoutActivation()
    {
        const string catalog = "ReviewReconciliation";
        const string session = "cs_review";
        var original = new
        {
            id = session, payment_status = "paid", amount_total = 999, currency = "eur",
            subscription = "sub_review", invoice = "in_review"
        };
        var calls = 0;
        using var stripe = new StripeRequests((request, _) =>
        {
            calls++;
            var eventId = request.RequestUri!.Segments.Last();
            if (eventId == "evt_missing") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var id = eventId == "evt_other" ? "evt_unrelated" : eventId;
            var type = eventId == "evt_type" ? "invoice.paid" : CheckoutCompleted;
            var data = new { @object = eventId == "evt_changed" ? original with { amount_total = 1 } : original };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id, type, data })
            });
        });
        await using var db = database.Open(catalog: catalog);
        await db.Database.MigrateAsync();
        await using var services = ReconciliationServices(catalog, StripeFixture.Gateway(stripe));
        string[] ids = ["evt_missing", "evt_other", "evt_type", "evt_changed"];
        foreach (var id in ids)
        {
            var body = JsonSerializer.Serialize(new { id, type = CheckoutCompleted, data = new { @object = original } });
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, (await ReceiveSignedAsync(services, body)).Status);
        }
        db.Subscriptions.Add(Subscription.CreatePending(Guid.NewGuid(), "pro", BillingCycle.Monthly, StripeFixture.Provider, session, clock.UtcNow));
        await db.SaveChangesAsync();
        var worker = services.GetRequiredService<WebhookReconciliationWorker>();
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(0, await worker.RunOnceAsync(default));
        clock.UtcNow = clock.UtcNow.AddDays(1);
        Assert.Equal(0, await worker.RunOnceAsync(default));
        Assert.Equal(ids.Length, calls);
        Assert.All(await db.WebhookEvents.AsNoTracking().ToListAsync(), receipt =>
        {
            Assert.True(receipt.RequiresReview);
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, receipt.Status);
            Assert.Equal(1, receipt.ReconciliationAttempts);
            Assert.Null(receipt.NextReconciliationAtUtc);
        });
        Assert.False(await db.Invoices.AnyAsync());
        Assert.Empty(sync.Plans);
    }

    private static async Task<WebhookHandleResultDto> ReceiveSignedAsync(ServiceProvider services, string body)
    {
        await using var scope = services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<PaymentWebhookHandler>();
        var result = await handler.HandleAsync(StripeFixture.Provider, body, StripeFixture.Sign(body));
        return Assert.IsType<WebhookHandleResultDto>(result.Value);
    }

    private ServiceProvider ReconciliationServices(string catalog, StripePaymentGateway gateway) =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton<IClock>(clock)
            .AddSingleton<IUserBillingPlanSync>(sync)
            .AddScoped(_ => database.Open(catalog: catalog))
            .AddScoped<IPaymentStore, BillingRepository>()
            .AddScoped<IBillingPlanDispatcher, BillingPlanDispatcher>()
            .AddScoped<PaymentSettlement>()
            .AddScoped<PaymentWebhookHandler>()
            .AddScoped<ReconcileStripeEventCommandHandler>()
            .AddSingleton<IPaymentGateway>(gateway)
            .AddSingleton<IStripeEventSource>(gateway)
            .AddSingleton<WebhookReconciliationWorker>()
            .BuildServiceProvider(validateScopes: true);
}
