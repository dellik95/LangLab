using System.Net;
using System.Net.Http.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;
using LangLab.Billing.Application.Features.Checkout.GetBillingStatus;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.TestFixtures;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class BillingWebhookSqlTests
{
    private const string PreviousCheckoutMigration = "20261214140237_TrackRefundTotalsAndSubscriptionDeadlines";

    [Fact]
    public async Task LostResponse_RetriesSameStripeOperation_ThenReplaysFromSqlOnlyForTheOriginalUserAndRequest()
    {
        var user = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        var calls = new List<(string Key, string Body)>();
        using var stripe = new StripeRequests(async (request, ct) =>
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            var fields = QueryHelpers.ParseQuery(body);
            var intentId = Guid.ParseExact(fields["metadata[checkoutIntentId]"].ToString(), "N");
            await using var verify = database.Open();
            var intent = await verify.CheckoutIntents.Include(x => x.Subscription).SingleAsync(x => x.Id == intentId, ct);
            Assert.Null(intent.Subscription.CheckoutSessionId);
            Assert.Equal(intent.UserId.ToString(), fields["client_reference_id"].ToString());
            var stripeKey = Assert.Single(request.Headers.GetValues("Idempotency-Key"));
            Assert.Equal($"langlab-checkout-{intentId:N}", stripeKey);
            Assert.DoesNotContain(key, stripeKey);
            calls.Add((stripeKey, body));
            if (calls.Count == 1) throw new HttpRequestException("Response lost after creation.");
            return SessionResponse($"cs_{intentId:N}");
        });
        var gateway = StripeFixture.Gateway(stripe);
        var failure = await StartCheckoutAsync(user, key, gateway);
        Assert.IsType<UnexpectedFailure>(Assert.IsType<DomainFailure>(failure.Value).Value);

        var retry = Assert.IsType<CheckoutSessionResponseDto>((await StartCheckoutAsync(user, key, gateway)).Value);
        Assert.Equal(calls[0], calls[1]);
        Assert.Equal(retry, Assert.IsType<CheckoutSessionResponseDto>((await StartCheckoutAsync(user, key, gateway)).Value));
        AssertConflict(await StartCheckoutAsync(user, key, gateway, plan: "team"), BillingErrorCodes.CheckoutKeyConflict);
        Assert.Equal(2, calls.Count);
        var other = Assert.IsType<CheckoutSessionResponseDto>((await StartCheckoutAsync(Guid.NewGuid(), key, gateway)).Value);
        Assert.NotEqual(retry.SessionId, other.SessionId);
        Assert.NotEqual(calls[0].Key, calls[2].Key);

        clock.UtcNow += CheckoutIntent.ReplayWindow;
        AssertConflict(await StartCheckoutAsync(user, key, gateway), BillingErrorCodes.CheckoutExpired);
        Assert.Equal(3, calls.Count);
        await using var db = database.Open();
        var saved = await db.CheckoutIntents.SingleAsync(x => x.UserId == user);
        Assert.Null(saved.MaskedIp);
        Assert.NotEqual(key, saved.KeyHash);
        Assert.Equal(saved.Id, (await db.Subscriptions.SingleAsync(x => x.UserId == user)).Id);
        Assert.Equal(retry.SessionId, (await db.WithdrawalConsents.SingleAsync(x => x.UserId == user)).CheckoutSessionId);
    }

    [Fact]
    public async Task TwoReplicas_RacingToInsertAndCallingDuringStripeIO_ShareOneSession()
    {
        var user = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        var calls = 0;
        using var stripe = new StripeRequests(async (_, _) =>
        {
            calls++;
            AssertConflict(await StartCheckoutAsync(user, key, StripeFixture.Gateway()), BillingErrorCodes.CheckoutInProgress);
            return SessionResponse($"cs_{key}");
        });
        var gateway = StripeFixture.Gateway(stripe);
        var contender = new BeforeFirstSave(async () =>
        {
            var winner = await StartCheckoutAsync(user, key, gateway);
            Assert.Equal($"cs_{key}", Assert.IsType<CheckoutSessionResponseDto>(winner.Value).SessionId);
        });
        var loser = await StartCheckoutAsync(user, key, gateway, contender);
        Assert.Equal($"cs_{key}", Assert.IsType<CheckoutSessionResponseDto>(loser.Value).SessionId);
        Assert.Equal(1, calls);
        await using var verify = database.Open();
        Assert.Equal(1, await verify.Subscriptions.CountAsync(x => x.UserId == user));
        Assert.Equal(1, await verify.WithdrawalConsents.CountAsync(x => x.UserId == user));
    }

    [Fact]
    public async Task SignedCheckoutBeforePostReturns_OnlyMatchingReferencesCanBindTheIntent()
    {
        var user = Guid.NewGuid();
        var key = Guid.NewGuid().ToString("N");
        var calls = 0;
        using var stripe = new StripeRequests(async (_, ct) =>
        {
            calls++;
            await using var db = database.Open();
            var intent = await db.CheckoutIntents.AsNoTracking().SingleAsync(x => x.UserId == user, ct);
            object Session(Guid owner, string currency = "eur", int amount = 999) => new
            {
                id = $"cs_{key}", client_reference_id = owner.ToString(),
                metadata = new { checkoutIntentId = intent.Id.ToString("N"), userId = owner.ToString(), planCode = "pro" },
                payment_status = "paid", amount_total = amount, currency,
                subscription = $"sub_{key}", invoice = $"in_{key}", customer = $"cus_{key}"
            };
            var mismatch = await SendAsync($"evt_invalid_{key}", "checkout.session.completed", Session(Guid.NewGuid()));
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, Assert.IsType<WebhookHandleResultDto>(mismatch.Value).Status);
            var underpaid = await SendAsync($"evt_underpaid_{key}", "checkout.session.completed", Session(user, amount: 1));
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, Assert.IsType<WebhookHandleResultDto>(underpaid.Value).Status);
            var invalid = await SendAsync($"evt_invalid_payment_{key}", "checkout.session.completed", Session(user, "usd"));
            Assert.Equal(BillingWebhookEvent.PendingReconciliation, Assert.IsType<WebhookHandleResultDto>(invalid.Value).Status);
            Assert.False(await db.WithdrawalConsents.AnyAsync(x => x.UserId == user, ct));
            var paid = await SendAsync($"evt_valid_{key}", "checkout.session.completed", Session(user));
            Assert.Equal(BillingWebhookEvent.Processed, Assert.IsType<WebhookHandleResultDto>(paid.Value).Status);
            return SessionResponse($"cs_{key}");
        });
        var gateway = StripeFixture.Gateway(stripe);
        AssertConflict(await StartCheckoutAsync(user, key, gateway), BillingErrorCodes.CheckoutConfirmed);
        AssertConflict(await StartCheckoutAsync(user, key, gateway), BillingErrorCodes.CheckoutConfirmed);
        Assert.Equal(1, calls);
        await using var verify = database.Open();
        Assert.Equal(SubscriptionStatus.Active, (await verify.Subscriptions.SingleAsync(x => x.UserId == user)).Status);
        Assert.Equal(1, await verify.Invoices.CountAsync(x => x.UserId == user));
        Assert.Equal(1, await verify.WithdrawalConsents.CountAsync(x => x.UserId == user));
        Assert.Equal(["pro"], sync.Plans);
    }

    [Fact]
    public async Task CheckoutMigration_EmptySchemaRollsBack_ButCannotDropStripeRequestHistory()
    {
        await using var db = database.Open(catalog: "CheckoutTransition");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync();
        await migrator.MigrateAsync(PreviousCheckoutMigration);
        await migrator.MigrateAsync();
        var handler = new CreateCheckoutSessionCommandHandler(new BillingRepository(db), StripeFixture.Gateway(), clock);
        var result = await handler.HandleAsync(Guid.NewGuid(), "buyer@example.org", "Buyer",
            new CreateCheckoutRequest("pro", "monthly", "DE"), null, "https://app.example.org", "durable");
        Assert.IsType<CheckoutSessionResponseDto>(result.Value);
        Assert.Equal(51007, (await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(PreviousCheckoutMigration))).Number);
        Assert.True(await db.CheckoutIntents.AnyAsync());
    }

    private async Task<Outcome<CheckoutSessionResponseDto>> StartCheckoutAsync(Guid user, string key,
        IPaymentGateway gateway, BeforeFirstSave? beforeSave = null, string plan = "pro")
    {
        await using var db = database.Open(beforeSave);
        var handler = new CreateCheckoutSessionCommandHandler(new BillingRepository(db), gateway, clock);
        return await handler.HandleAsync(user, "buyer@example.org", "Buyer", new CreateCheckoutRequest(plan, "monthly", "DE"),
            "127.0.0.0", "https://app.example.org", key);
    }

    private static void AssertConflict(Outcome<CheckoutSessionResponseDto> result, string code) =>
        Assert.Equal(code, Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(result.Value).Value).Code);

    private static HttpResponseMessage SessionResponse(string session) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { id = session, url = $"https://checkout.example.invalid/{session}" })
    };

    private sealed class StripeRequests(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
    }
}
