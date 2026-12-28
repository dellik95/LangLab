using LangLab.TestFixtures;
using System.Text.Json;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Outbox;
using Microsoft.Extensions.Logging.Abstractions;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed partial class BillingWebhookSqlTests : IClassFixture<BillingWebhookSqlTests.Database>
{
    public sealed class Database : IAsyncLifetime
    {
        private readonly MsSqlContainer sql = TestContainers.CreateSqlServer();

        public BillingDbContext Open(SaveChangesInterceptor? interceptor = null, string? catalog = null)
        {
            var connection = new SqlConnectionStringBuilder(sql.GetConnectionString());
            if (catalog is not null) connection.InitialCatalog = catalog;
            var options = new DbContextOptionsBuilder<BillingDbContext>()
                .UseSqlServer(connection.ConnectionString, s => s.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name));
            if (interceptor is not null) options.AddInterceptors(interceptor);
            return new BillingDbContext(options.Options);
        }

        public IdentityDbContext OpenIdentity(SaveChangesInterceptor? interceptor = null, string? catalog = null)
        {
            var connection = new SqlConnectionStringBuilder(sql.GetConnectionString());
            if (catalog is not null) connection.InitialCatalog = catalog;
            var options = new DbContextOptionsBuilder<IdentityDbContext>()
                .UseSqlServer(connection.ConnectionString, s => s.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));
            if (interceptor is not null) options.AddInterceptors(interceptor);
            return new IdentityDbContext(options.Options);
        }

        public async Task InitializeAsync()
        {
            await sql.StartAsync();
            await using var db = Open();
            await db.Database.MigrateAsync();
            await using var identity = OpenIdentity();
            await identity.Database.MigrateAsync();
        }

        public Task DisposeAsync() => sql.DisposeAsync().AsTask();
    }

    private readonly Database database;
    private readonly Clock clock = new();
    private readonly PlanSync sync = new();

    public BillingWebhookSqlTests(Database database) => this.database = database;

    [Fact]
    public async Task UpgradeAndRollback_PreserveAgreementsAndRefuseUnresolvedData()
    {
        const string previous = "20261208215034_RecordDeletionReceipts";
        const string upgrade = "20261214110411_ReconcileBillingWebhooks";
        await using var db = database.Open(catalog: "BillingTransition");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(previous);
        var user = Guid.NewGuid();
        var original = Subscription.CreatePending(user, "pro", BillingCycle.Monthly, StripeFixture.Provider, "cs_shared", clock.UtcNow);
        var duplicate = Subscription.CreatePending(user, "pro", BillingCycle.Monthly, StripeFixture.Provider, "cs_shared", clock.UtcNow);
        // The current EF model has columns that do not exist at this historical migration.
        foreach (var row in new[] { original, duplicate })
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO [billing].[Subscriptions]
                    (Id, UserId, PlanCode, BillingCycle, Status, Provider, ExternalSubscriptionId, CheckoutSessionId,
                     CurrentPeriodStartUtc, CurrentPeriodEndUtc, CancelAtPeriodEnd, CreatedAtUtc, UpdatedAtUtc)
                VALUES ({row.Id}, {row.UserId}, {row.PlanCode}, {row.BillingCycle.ToString()}, {row.Status.ToString()},
                    {row.Provider}, {row.ExternalSubscriptionId}, {row.CheckoutSessionId}, {row.CurrentPeriodStartUtc},
                    {row.CurrentPeriodEndUtc}, {row.CancelAtPeriodEnd}, {row.CreatedAtUtc}, {row.UpdatedAtUtc})
                """);
        }

        var collision = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(upgrade));
        Assert.Equal(51001, collision.Number);
        Assert.Equal(2, await db.Subscriptions.CountAsync());
        Assert.Equal(1, await db.Subscriptions.Where(s => s.Id == duplicate.Id).ExecuteDeleteAsync());
        await migrator.MigrateAsync(upgrade);

        var receipt = BillingWebhookEvent.Create(StripeFixture.Provider, "evt_pending", "invoice.paid", new string('a', 64), clock.UtcNow);
        receipt.AwaitPlanSync(original.Id);
        // Exercise the historical schema without referencing newer retry columns.
        await InsertHistoricalReceiptAsync(db, receipt);
        var unsafeRollback = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(previous));
        Assert.Equal(51002, unsafeRollback.Number);
        await db.WebhookEvents.Where(e => e.Id == receipt.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(e => e.Status, BillingWebhookEvent.Processed)
            .SetProperty(e => e.PendingPlanSubscriptionId, (Guid?)null));
        await migrator.MigrateAsync(previous);
        await migrator.MigrateAsync(upgrade);

        db.ChangeTracker.Clear();
        Assert.Equal(original.Id, await db.Subscriptions.Select(s => s.Id).SingleAsync());
        Assert.Equal(BillingWebhookEvent.Processed, await db.WebhookEvents.Select(e => e.Status).SingleAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentFullRefunds_CommitOneCreditAndOneRevocation(bool sameEventId)
    {
        var key = Guid.NewGuid().ToString("N");
        var user = Guid.NewGuid();
        await SeedCheckoutAsync(user, key);
        await CheckoutAsync(key, key);
        sync.Plans.Clear();
        var charge = new { payment_intent = $"pi_{key}", amount_refunded = 999, currency = "eur" };
        var firstId = $"evt_refund_{key}";
        var secondId = sameEventId ? firstId : $"evt_retry_{key}";

        var competingWrite = new BeforeFirstSave(async () =>
        {
            var first = await SendAsync(firstId, "charge.refunded", charge);
            Assert.Equal("Processed", Assert.IsType<WebhookHandleResultDto>(first.Value).Status);
        });
        var result = await SendAsync(secondId, "charge.refunded", charge, competingWrite);
        if (sameEventId)
        {
            Assert.True(Assert.IsType<WebhookHandleResultDto>(result.Value).AlreadyProcessed);
        }
        else
        {
            Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(result.Value).Value);
            var retry = await SendAsync(secondId, "charge.refunded", charge);
            Assert.Equal("Processed", Assert.IsType<WebhookHandleResultDto>(retry.Value).Status);
        }

        await using var verify = database.Open();
        var documents = await verify.Invoices.Where(i => i.UserId == user).ToListAsync();
        var original = Assert.Single(documents, i => i.Kind == InvoiceKind.Invoice);
        var credit = Assert.Single(documents, i => i.Kind == InvoiceKind.CreditNote);
        Assert.Equal(InvoiceStatus.Refunded, original.Status);
        Assert.Equal(original.Id, credit.RelatedInvoiceId);
        Assert.Equal(-original.TotalCents, credit.TotalCents);
        Assert.Equal(["free"], sync.Plans);
        Assert.Equal(sameEventId ? 1 : 2, await verify.WebhookEvents.CountAsync(e =>
            (e.ExternalEventId == firstId || e.ExternalEventId == secondId) && e.Status == "Processed"));
    }

    [Fact]
    public async Task CompetingCheckouts_OnlyOneCanClaimTheSameExternalSubscription()
    {
        var a = Guid.NewGuid().ToString("N");
        var b = Guid.NewGuid().ToString("N");
        var user = Guid.NewGuid();
        await SeedCheckoutAsync(user, a);
        await SeedCheckoutAsync(user, b);

        var loser = await CheckoutAsync(b, a, new BeforeFirstSave(async () =>
        {
            var winner = await CheckoutAsync(a, a);
            Assert.Equal("Processed", Assert.IsType<WebhookHandleResultDto>(winner.Value).Status);
        }));
        Assert.IsType<ConflictFailure>(Assert.IsType<DomainFailure>(loser.Value).Value);
        var retry = await CheckoutAsync(b, a);
        Assert.Equal("PendingReconciliation", Assert.IsType<WebhookHandleResultDto>(retry.Value).Status);

        await using var verify = database.Open();
        var active = await verify.Subscriptions.SingleAsync(s => s.ExternalSubscriptionId == $"sub_{a}");
        Assert.Equal($"cs_{a}", active.CheckoutSessionId);
        Assert.Equal(SubscriptionStatus.Incomplete,
            (await verify.Subscriptions.SingleAsync(s => s.CheckoutSessionId == $"cs_{b}")).Status);
        Assert.Equal(1, await verify.Invoices.CountAsync(i => i.UserId == user));
        Assert.Equal(["pro"], sync.Plans);
        Assert.Equal(1, (await verify.PlanStates.SingleAsync(s => s.UserId == user)).Revision);
        Assert.False(await verify.OutboxMessages.AnyAsync(m => m.DedupeKey == $"billing.plan-changed.v1:{user:N}:2"));
    }

    private static Task InsertHistoricalReceiptAsync(BillingDbContext db, BillingWebhookEvent receipt) =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO [billing].[WebhookEvents]
                (Id, Provider, ExternalEventId, EventType, PayloadHash, Status, PendingPlanSubscriptionId, ProcessedAtUtc)
            VALUES ({receipt.Id}, {receipt.Provider}, {receipt.ExternalEventId}, {receipt.EventType},
                {receipt.PayloadHash}, {receipt.Status}, {receipt.PendingPlanSubscriptionId}, {receipt.ProcessedAtUtc})
            """);

    private async Task SeedCheckoutAsync(Guid user, string key)
    {
        await using var db = database.Open();
        db.Subscriptions.Add(Subscription.CreatePending(user, "pro", BillingCycle.Monthly, StripeFixture.Provider, $"cs_{key}", clock.UtcNow));
        await db.SaveChangesAsync();
    }

    private Task<Outcome<WebhookHandleResultDto>> CheckoutAsync(string session, string subscription, BeforeFirstSave? beforeSave = null) =>
        SendAsync($"evt_{session}", "checkout.session.completed",
            new { id = $"cs_{session}", payment_status = "paid", amount_total = 999, currency = "eur", subscription = $"sub_{subscription}", payment_intent = $"pi_{session}" }, beforeSave);

    private async Task<Outcome<WebhookHandleResultDto>> SendAsync(string id, string type, object data, BeforeFirstSave? beforeSave = null)
    {
        await using var db = database.Open(beforeSave);
        var repo = new BillingRepository(db);
        var dispatcher = new BillingPlanDispatcher(db, sync, clock, NullLogger<BillingPlanDispatcher>.Instance);
        var handler = new PaymentWebhookHandler(repo, StripeFixture.Gateway(), clock, new PaymentSettlement(repo, dispatcher, clock));
        var payload = JsonSerializer.Serialize(new { id, type, data = new { @object = data } });
        return await handler.HandleAsync(StripeFixture.Provider, payload, StripeFixture.Sign(payload));
    }

    // Deterministically commit a second request after the first read and before its SQL write.
    private sealed class BeforeFirstSave(Func<Task> competingWrite) : SaveChangesInterceptor
    {
        private bool invoked;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!invoked)
            {
                invoked = true;
                await competingWrite();
            }
            return result;
        }
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class PlanSync : IUserBillingPlanSync
    {
        public List<string> Plans { get; } = [];

        public Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default)
        {
            Plans.Add(update.PlanCode);
            return Task.FromResult(BillingPlanResult.Applied);
        }
    }
}
