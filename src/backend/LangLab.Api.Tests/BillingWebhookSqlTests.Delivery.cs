using LangLab.TestFixtures;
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
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class BillingWebhookSqlTests
{
    [Fact]
    public async Task OutboxAndInboxMigrations_CanRollBackBeforePublishingAndProtectLiveRevisions()
    {
        const string catalog = "PlanDeliveryMigration";
        const string previousBilling = "20261214110411_ReconcileBillingWebhooks";
        const string previousIdentity = "20261208215033_RecordDeletionReceipts";
        await using var billing = database.Open(catalog: catalog);
        await using var identity = database.OpenIdentity(catalog: catalog);
        var sender = billing.GetService<IMigrator>();
        var receiver = identity.GetService<IMigrator>();
        await receiver.MigrateAsync();
        await sender.MigrateAsync();
        await sender.MigrateAsync(previousBilling);
        await receiver.MigrateAsync(previousIdentity);
        await receiver.MigrateAsync();
        await sender.MigrateAsync();

        var user = User.Register(Email.FromTrusted("rollback@example.org"), "test", "Test", "uk", "es");
        identity.Users.Add(user);
        await identity.SaveChangesAsync();
        var sub = Subscription.CreatePending(user.Id, "pro", BillingCycle.Monthly, StripeFixture.Provider, "cs_roll", clock.UtcNow);
        sub.Activate("sub_roll", clock.UtcNow, clock.UtcNow.AddMonths(1), clock.UtcNow);
        billing.Subscriptions.Add(sub);
        var messageId = Guid.NewGuid();
        var repo = new BillingRepository(billing);
        await repo.StagePlanChangeAsync(sub.Id, messageId, clock.UtcNow, default);
        Assert.True(await repo.TrySaveSettlementAsync());
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var dispatcher = new BillingPlanDispatcher(billing, Receiver(identity, cache), clock, NullLogger<BillingPlanDispatcher>.Instance);
        Assert.True(await dispatcher.TryDeliverAsync(messageId, default));
        Assert.Equal(51003, (await Assert.ThrowsAsync<SqlException>(() => sender.MigrateAsync(previousBilling))).Number);
        Assert.Equal(51004, (await Assert.ThrowsAsync<SqlException>(() => receiver.MigrateAsync(previousIdentity))).Number);
        Assert.Equal(1, (await billing.PlanStates.AsNoTracking().SingleAsync()).Revision);
        Assert.Equal(1, await identity.Users.Where(u => u.Id == user.Id).Select(u => u.BillingPlanRevision).SingleAsync());
    }

    [Fact]
    public async Task CrashAfterBillingCommit_WorkerRestoresAccessWithoutWebhookRedelivery()
    {
        var user = await RegisterAsync();
        var messageId = await CommitWithoutDeliveryAsync(user);
        await using var services = Services();
        var worker = services.GetRequiredService<BillingPlanWorker>();
        Assert.True(await worker.RunOnceAsync(default) >= 1);
        await AssertConfirmedAsync(user, messageId, "pro", 1);

        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.RunOnceAsync(stopped.Token));
        Assert.Equal(0, await worker.RunOnceAsync(default));
    }

    [Fact]
    public async Task LostAcknowledgement_ReplayOnlyConfirmsExistingInboxEntry()
    {
        var user = await RegisterAsync();
        var id = await CommitWithoutDeliveryAsync(user);
        await using var services = Services();
        await using (var scope = services.CreateAsyncScope())
        await using (var db = database.Open(new BeforeFirstSave(() => throw new TimeoutException())))
        {
            var receiver = scope.ServiceProvider.GetRequiredService<IUserBillingPlanSync>();
            var dispatcher = new BillingPlanDispatcher(db, receiver, clock, NullLogger<BillingPlanDispatcher>.Instance);
            Assert.False(await dispatcher.TryDeliverAsync(id, default));
        }

        await using var before = database.OpenIdentity();
        var version = (await before.Users.AsNoTracking().SingleAsync(u => u.Id == user)).RowVersion;
        Assert.True(await before.ProcessedMessages.AnyAsync(p => p.MessageId == id));
        await using (var billing = database.Open())
        {
            Assert.Null((await billing.OutboxMessages.SingleAsync(m => m.Id == id)).ProcessedAtUtc);
            Assert.Equal("PendingPlanSync", (await billing.WebhookEvents.SingleAsync(e => e.Id == id)).Status);
        }

        await services.GetRequiredService<BillingPlanWorker>().RunOnceAsync(default);
        await AssertConfirmedAsync(user, id, "pro", 1);
        var after = (await before.Users.AsNoTracking().SingleAsync(u => u.Id == user)).RowVersion;
        Assert.Equal(version, after);
    }

    [Fact]
    public async Task CompetingConsumers_DuplicateCannotChangeTheUserTwice()
    {
        var user = await RegisterAsync();
        var update = new BillingPlanUpdate(Guid.NewGuid(), user, Guid.NewGuid(), 1, "pro");
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await using var losingContext = database.OpenIdentity(new BeforeFirstSave(async () =>
        {
            await using var winner = database.OpenIdentity();
            Assert.Equal(BillingPlanResult.Applied, await Receiver(winner, cache).ApplyAsync(update));
        }));

        Assert.Equal(BillingPlanResult.AlreadyHandled, await Receiver(losingContext, cache).ApplyAsync(update));
        await using var verify = database.OpenIdentity();
        Assert.Equal(1, await verify.ProcessedMessages.CountAsync(m => m.MessageId == update.MessageId));
        Assert.Equal(1, (await verify.Users.SingleAsync(u => u.Id == user)).BillingPlanRevision);
    }

    [Fact]
    public async Task UncommittedInbox_DoesNotAcknowledgeAndRecoversAfterBackoff()
    {
        var user = await RegisterAsync();
        var id = await CommitWithoutDeliveryAsync(user);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await using (var identity = database.OpenIdentity(new BeforeFirstSave(() => throw new TimeoutException())))
        await using (var billing = database.Open())
        {
            var dispatcher = new BillingPlanDispatcher(billing, Receiver(identity, cache), clock, NullLogger<BillingPlanDispatcher>.Instance);
            Assert.False(await dispatcher.TryDeliverAsync(id, default));
        }

        await using var verify = database.OpenIdentity();
        Assert.False(await verify.ProcessedMessages.AnyAsync(p => p.MessageId == id));
        Assert.Equal("free", (await verify.Users.AsNoTracking().SingleAsync(u => u.Id == user)).PlanCode);
        await using var services = Services();
        var worker = services.GetRequiredService<BillingPlanWorker>();
        Assert.Equal(0, await worker.RunOnceAsync(default));
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        Assert.Equal(1, await worker.RunOnceAsync(default));
        await AssertConfirmedAsync(user, id, "pro", 1);
    }

    [Fact]
    public async Task OutOfOrderDelivery_NewerCancellationWinsAndBothMessagesAreAcknowledged()
    {
        var user = await RegisterAsync();
        var old = await CommitWithoutDeliveryAsync(user);
        var newer = Guid.NewGuid();
        await using (var db = database.Open())
        {
            var sub = await db.Subscriptions.SingleAsync(s => s.UserId == user);
            sub.CancelImmediately(clock.UtcNow);
            var repo = new BillingRepository(db);
            await repo.StagePlanChangeAsync(sub.Id, newer, clock.UtcNow, default);
            Assert.True(await repo.TrySaveSettlementAsync());
        }

        await using var services = Services();
        foreach (var id in new[] { newer, old })
        {
            await using var scope = services.CreateAsyncScope();
            Assert.True(await scope.ServiceProvider.GetRequiredService<IBillingPlanDispatcher>().TryDeliverAsync(id, default));
        }
        await AssertConfirmedAsync(user, old, "free", 2);
        await using var identity = database.OpenIdentity();
        Assert.True(await identity.ProcessedMessages.AnyAsync(p => p.MessageId == newer));
    }

    [Fact]
    public async Task MissingUserAndInvalidPayload_RequireReviewWithoutBlockingLegacyRecovery()
    {
        var missing = await CommitWithoutDeliveryAsync(Guid.NewGuid());
        var user = await RegisterAsync();
        var legacy = BillingWebhookEvent.Create(StripeFixture.Provider, Guid.NewGuid().ToString("N"), "invoice.paid", new string('b', 64), clock.UtcNow);
        var malformed = new OutboxMessage { Type = "billing.plan-changed.v1", PayloadJson = "{", OccurredAtUtc = clock.UtcNow };
        await using (var db = database.Open())
        {
            var sub = Subscription.CreatePending(user, "team", BillingCycle.Monthly, StripeFixture.Provider, $"cs_{user:N}", clock.UtcNow);
            sub.Activate($"sub_{user:N}", clock.UtcNow, clock.UtcNow.AddMonths(1), clock.UtcNow);
            legacy.AwaitPlanSync(sub.Id);
            db.AddRange(sub, legacy, malformed);
            await db.SaveChangesAsync();
            await BillingDataUpgrade.ApplyAsync(db);
            await BillingDataUpgrade.ApplyAsync(db);
            Assert.Single(await db.OutboxMessages.Where(x => x.Id == legacy.Id).ToListAsync());
        }

        await using var services = Services();
        var worker = services.GetRequiredService<BillingPlanWorker>();
        Assert.Equal(1, await worker.RunOnceAsync(default));
        Assert.Equal(0, await worker.RunOnceAsync(default));
        await AssertConfirmedAsync(user, legacy.Id, "team", 1);
        await using var verify = database.Open();
        var rejected = await verify.OutboxMessages.Where(m => m.Id == missing || m.Id == malformed.Id)
            .Where(m => EF.Property<bool>(m, "RequiresReview") && m.ProcessedAtUtc == null && m.RetryCount == 1)
            .Select(m => m.Error).OrderBy(e => e).ToListAsync();
        Assert.Equal(["InvalidPayload", "UserUnavailable"], rejected);
        await using var identity = database.OpenIdentity();
        Assert.False(await identity.ProcessedMessages.AnyAsync(m => m.MessageId == missing || m.MessageId == malformed.Id));
    }

    [Fact]
    public async Task ConcurrentAgreements_OptimisticConflictRollsBackTheLosingDecision()
    {
        var user = await RegisterAsync();
        var a = Guid.NewGuid().ToString("N");
        var b = Guid.NewGuid().ToString("N");
        await SeedCheckoutAsync(user, a);
        await SeedCheckoutAsync(user, b);

        var loser = await CheckoutAsync(b, b, new BeforeFirstSave(async () =>
        {
            var winner = await CheckoutAsync(a, a);
            Assert.Equal("Processed", Assert.IsType<WebhookHandleResultDto>(winner.Value).Status);
        }));
        Assert.IsType<LangLab.BuildingBlocks.Domain.Outcomes.DomainFailure>(loser.Value);
        await using var verify = database.Open();
        Assert.Equal(1, await verify.Invoices.CountAsync(i => i.UserId == user));
        Assert.False(await verify.WebhookEvents.AnyAsync(e => e.ExternalEventId == $"evt_{b}"));
        Assert.Equal(1, await verify.OutboxMessages.CountAsync(m => m.DedupeKey!.StartsWith($"billing.plan-changed.v1:{user:N}:")));
        Assert.Equal("Processed", Assert.IsType<WebhookHandleResultDto>((await CheckoutAsync(b, b)).Value).Status);
        Assert.Equal(2, (await verify.PlanStates.SingleAsync(s => s.UserId == user)).Revision);
    }

    private async Task<Guid> RegisterAsync()
    {
        await using var db = database.OpenIdentity();
        var user = User.Register(Email.FromTrusted($"{Guid.NewGuid():N}@example.org"), "test", "Test", "uk", "es");
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    [Fact]
    public async Task Grace_expires_once_at_the_deadline_even_without_another_webhook()
    {
        var user = await RegisterAsync();
        await CommitWithoutDeliveryAsync(user);
        await using var services = Services();
        var worker = services.GetRequiredService<BillingPlanWorker>();
        await worker.RunOnceAsync(default);
        await using (var db = database.Open())
        {
            var subscription = await db.Subscriptions.SingleAsync(s => s.UserId == user);
            subscription.MarkPastDue(clock.UtcNow.AddMinutes(1), clock.UtcNow);
            subscription.MarkPastDue(clock.UtcNow.AddDays(5), clock.UtcNow);
            await db.SaveChangesAsync();
        }

        await worker.RunOnceAsync(default);
        await using var identity = database.OpenIdentity();
        Assert.Equal("pro", (await identity.Users.AsNoTracking().SingleAsync(u => u.Id == user)).PlanCode);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        await Task.WhenAll(worker.RunOnceAsync(default), worker.RunOnceAsync(default));
        await worker.RunOnceAsync(default);
        var account = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == user);
        Assert.Equal("free", account.PlanCode);
        Assert.Equal(2, account.BillingPlanRevision);
    }

    private async Task<Guid> CommitWithoutDeliveryAsync(Guid user)
    {
        var key = Guid.NewGuid().ToString("N");
        await SeedCheckoutAsync(user, key);
        await using var db = database.Open();
        var repo = new BillingRepository(db);
        var settlement = new PaymentSettlement(repo, new StoppedDispatcher(), clock);
        var handler = new PaymentWebhookHandler(repo, StripeFixture.Gateway(), clock, settlement);
        var body = JsonSerializer.Serialize(new
        {
            id = $"evt_{key}", type = "checkout.session.completed",
            data = new { @object = new { id = $"cs_{key}", payment_status = "paid", amount_total = 999, currency = "eur", subscription = $"sub_{key}", payment_intent = $"pi_{key}" } }
        });
        var result = await handler.HandleAsync(StripeFixture.Provider, body, StripeFixture.Sign(body));
        Assert.Equal("PendingPlanSync", Assert.IsType<WebhookHandleResultDto>(result.Value).Status);
        Assert.Equal(1, await db.Invoices.CountAsync(i => i.UserId == user));
        return (await db.WebhookEvents.SingleAsync(e => e.ExternalEventId == $"evt_{key}")).Id;
    }

    private async Task AssertConfirmedAsync(Guid user, Guid id, string plan, long revision)
    {
        await using var identity = database.OpenIdentity();
        var account = await identity.Users.SingleAsync(u => u.Id == user);
        Assert.Equal(plan, account.PlanCode);
        Assert.Equal(revision, account.BillingPlanRevision);
        Assert.Equal(1, await identity.ProcessedMessages.CountAsync(p => p.MessageId == id));
        await using var billing = database.Open();
        Assert.NotNull((await billing.OutboxMessages.SingleAsync(m => m.Id == id)).ProcessedAtUtc);
        Assert.Equal("Processed", (await billing.WebhookEvents.SingleAsync(e => e.Id == id)).Status);
    }

    private UserBillingPlanSyncService Receiver(IdentityDbContext db, IMemoryCache cache) =>
        new(db, clock, new UserEntitlementChecker(db, cache));

    private ServiceProvider Services() => new ServiceCollection()
        .AddLogging().AddMemoryCache()
        .AddSingleton<IClock>(clock)
        .AddScoped(_ => database.Open())
        .AddScoped(_ => database.OpenIdentity())
        .AddScoped<IEntitlementChecker, UserEntitlementChecker>()
        .AddScoped<IUserBillingPlanSync, UserBillingPlanSyncService>()
        .AddScoped<IBillingRepository, BillingRepository>()
        .AddScoped<IPaymentStore>(sp => sp.GetRequiredService<IBillingRepository>())
        .AddScoped<IBillingPlanDispatcher, BillingPlanDispatcher>()
        .AddScoped<ConfirmCancellationCommandHandler>()
        .AddSingleton<IPaymentGateway, DisabledPaymentGateway>()
        .AddSingleton<BillingPlanWorker>()
        .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    private sealed class StoppedDispatcher : IBillingPlanDispatcher
    {
        public Task<bool> TryDeliverAsync(Guid messageId, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
