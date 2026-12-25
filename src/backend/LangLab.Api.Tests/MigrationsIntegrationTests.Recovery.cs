using LangLab.BuildingBlocks.Infrastructure.Recovery;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Outbox;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Security;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Domain.Enums;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class MigrationsIntegrationTests
{
    private IdentityDbContext RecoveryIdentity() => new(new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
            sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name)).Options);

    private AiDbContext RecoveryAi() => new(new DbContextOptionsBuilder<AiDbContext>()
        .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
            sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options);

    [Fact]
    public async Task Module_data_upgrades_are_repeatable_and_leave_ambiguous_replies_and_real_customer_ids_intact()
    {
        await using var identity = RecoveryIdentity();
        await using var content = new ContentDbContext(LearningOptions());
        await using var ai = RecoveryAi();
        await using var billing = new BillingDbContext(new DbContextOptionsBuilder<BillingDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(),
                sql => sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name)).Options);
        await using var placement = new PlacementDbContext(new DbContextOptionsBuilder<PlacementDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(),
                sql => sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name)).Options);
        await identity.Database.MigrateAsync();
        await content.Database.MigrateAsync();
        await placement.Database.MigrateAsync();
        await ai.Database.MigrateAsync();
        await billing.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var user = User.Register(Email.FromTrusted("test@example.com"), "hash", "Test", "en", "es");
        identity.Users.Add(user);
        identity.Entry(user).Property(x => x.PlanCode).CurrentValue = "premium";
        identity.Entry(user).Property(x => x.ManualPlanCode).CurrentValue = "premium";
        await identity.SaveChangesAsync();

        var current = PlacementAttempt.Create(user.Id, LanguageCode.FromTrusted("es"), "uk", 0, "A2", 18, now);
        var obsolete = PlacementAttempt.Create(Guid.NewGuid(), LanguageCode.FromTrusted("es"), "uk", 0, "A2", 8, now);
        placement.AddRange(current, obsolete);
        await placement.SaveChangesAsync();

        var chat = AiConversation.Create(user.Id, "es", "uk", "A1", "tutor", "Test", now);
        ai.AiConversations.Add(chat);
        AiMessage AddPair(int index, string trace)
        {
            var question = AiMessage.CreateUser(chat.Id, index, "test", $"turn-{index}", now);
            question.MarkCompleted(trace);
            ai.AiMessages.AddRange(question, AiMessage.CreateAssistant(chat.Id, index + 1, "reply", "{}", "v1", "mock", trace, now));
            return question;
        }
        var unique = AddPair(1, "unique");
        AddPair(3, "shared");
        AddPair(5, "shared");
        await ai.SaveChangesAsync();

        var pending = BillingCustomer.Create(user.Id, BillingProviders.Stripe, $"cus_{user.Id:N}"[..20],
            "ES", null, "Test", "test@example.com", now);
        var linked = BillingCustomer.Create(Guid.NewGuid(), BillingProviders.Stripe, "cus_0123456789abcdef",
            "ES", null, "Test", "test@example.com", now);
        billing.Customers.AddRange(pending, linked);
        await billing.SaveChangesAsync();

        for (var pass = 0; pass < 2; pass++)
        {
            await IdentityDataUpgrade.ApplyAsync(identity);
            await ContentDataUpgrade.ApplyAsync(content);
            await PlacementDataUpgrade.ApplyAsync(placement);
            await AiDataUpgrade.ApplyAsync(ai);
            await BillingDataUpgrade.ApplyAsync(billing);
        }

        var account = await identity.Users.AsNoTracking().SingleAsync();
        Assert.Equal("pro", account.PlanCode);
        Assert.Equal("pro", account.ManualPlanCode);
        Assert.Equal(1, (await placement.Set<PlacementAttempt>().AsNoTracking().SingleAsync(x => x.Id == current.Id)).BankVersion);
        Assert.Equal(PlacementAttemptStatus.Abandoned,
            (await placement.Set<PlacementAttempt>().AsNoTracking().SingleAsync(x => x.Id == obsolete.Id)).Status);
        Assert.Equal(unique.Id, (await ai.AiMessages.AsNoTracking().SingleAsync(x => x.ReplyToMessageId != null)).ReplyToMessageId);
        Assert.Equal(BillingCustomer.PendingReference(user.Id),
            (await billing.Customers.AsNoTracking().SingleAsync(x => x.Id == pending.Id)).ExternalCustomerId);
        Assert.Equal(linked.ExternalCustomerId,
            (await billing.Customers.AsNoTracking().SingleAsync(x => x.Id == linked.Id)).ExternalCustomerId);
    }

    [Fact]
    public async Task Recovery_tool_rechecks_learning_evidence_and_never_reduces_retained_totals()
    {
        await using var identity = RecoveryIdentity();
        await using var content = new ContentDbContext(LearningOptions());
        await identity.Database.MigrateAsync();
        await content.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var user = User.Register(Email.FromTrusted("learn-repair@example.org"), "hash", "Test", "en", "es");
        identity.Users.Add(user);
        await identity.SaveChangesAsync();

        var day = DateOnly.FromDateTime(now.UtcDateTime);
        var language = LanguageCode.FromTrusted("es");
        LearningActivity Study(string id) => LearningActivity.Create(user.Id, null, language,
            LearningActivityKind.LessonStudy, now, day, "UTC", 30, id);
        content.XpTransactions.Add(XpTransaction.Create(user.Id, language, XpEventType.LessonCompleted,
            20, "lesson-complete:abc", day, "UTC", now));
        content.LearningActivities.Add(Study("study-1"));
        await content.SaveChangesAsync();

        var runner = new RecoveryRunner(_sqlContainer.GetConnectionString());
        var target = new RecoveryTarget(RecoveryArea.Learning, user.Id, "es");
        var preview = await runner.RunAsync(target);
        Assert.Equal(RecoveryStatus.Preview, preview.Status);
        Assert.NotNull(preview.Confirmation);
        var second = Study("study-2");
        content.LearningActivities.Add(second);
        await content.SaveChangesAsync();
        Assert.Equal(RecoveryStatus.Stale, (await runner.RunAsync(target, preview.Confirmation)).Status);
        Assert.False(await content.UserLanguageStats.AnyAsync());

        var current = await runner.RunAsync(target);
        Assert.Equal(RecoveryStatus.Applied, (await runner.RunAsync(target, current.Confirmation)).Status);
        var stats = await content.UserLanguageStats.AsNoTracking().SingleAsync();
        Assert.Equal((20, 1, 60), (stats.TotalXp, stats.CompletedLessonsCount, stats.TotalStudySeconds));
        Assert.Equal(RecoveryStatus.NoChange, (await runner.RunAsync(target, current.Confirmation)).Status);
        content.LearningActivities.Remove(second);
        await content.SaveChangesAsync();
        Assert.Equal(RecoveryStatus.NeedsReview, (await runner.RunAsync(target)).Status);
        Assert.Equal(60, (await content.UserLanguageStats.AsNoTracking().SingleAsync()).TotalStudySeconds);

        content.LearningActivities.AddRange(Study("study-3"), Study("study-4"));
        await content.SaveChangesAsync();
        var beforeDeletion = await runner.RunAsync(target);
        Assert.Equal(RecoveryStatus.Preview, beforeDeletion.Status);
        identity.DataRequests.Add(DataRequest.CreateDeletion(user.Id, now));
        await identity.SaveChangesAsync();
        Assert.Equal(RecoveryStatus.NeedsReview, (await runner.RunAsync(target, beforeDeletion.Confirmation)).Status);
        Assert.Equal(60, (await content.UserLanguageStats.AsNoTracking().SingleAsync()).TotalStudySeconds);
    }

    [Fact]
    public async Task Recovery_tool_restores_outstanding_reservations_then_resumes_only_confirmed_deletions()
    {
        await using var identity = RecoveryIdentity();
        await using var content = new ContentDbContext(LearningOptions());
        await using var community = new CommunityDbContext(new DbContextOptionsBuilder<CommunityDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(CommunitySchema.MigrationsHistoryTable, CommunitySchema.Name)).Options);
        await using var notifications = new NotificationsDbContext(new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name)).Options);
        await using var placement = new PlacementDbContext(new DbContextOptionsBuilder<PlacementDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name)).Options);
        await using var translation = new TranslationDbContext(new DbContextOptionsBuilder<TranslationDbContext>()
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(TranslationSchema.MigrationsHistoryTable, TranslationSchema.Name)).Options);
        await using var ai = RecoveryAi();
        await identity.Database.MigrateAsync();
        await content.Database.MigrateAsync();
        await placement.Database.MigrateAsync();
        await community.Database.MigrateAsync();
        await notifications.Database.MigrateAsync();
        await translation.Database.MigrateAsync();
        await ai.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var user = User.Register(Email.FromTrusted("ai-repair@example.org"), "hash", "Test", "en", "es");
        identity.Users.Add(user);
        await identity.SaveChangesAsync();
        const string period = "2026-12";
        const string agent = AiAgentKeys.ExerciseGenerator;
        var quota = AiQuota.Create(user.Id, agent, period, 1000, 10m, now);
        quota.Reserve(100, 2m, now, quota.MonthlyTokenLimit);
        ai.AiQuotas.Add(quota);
        ai.UsageReservations.Add(UsageReservation.Create(user.Id, "key", agent, period, 20, 1m, "hash", "trace", now));
        await ai.SaveChangesAsync();
        translation.TranslationEntries.Add(TranslationEntry.Create(user.Id, "first", "uk", "es", "uk", "A1", "Так", "Sí", "{}", "trace", now));
        await translation.SaveChangesAsync();
        content.UserLanguageStats.Add(UserLanguageStats.Create(user.Id, LanguageCode.FromTrusted("es"), now));
        await content.SaveChangesAsync();

        var runner = new RecoveryRunner(_sqlContainer.GetConnectionString());
        var target = new RecoveryTarget(RecoveryArea.Quota, quota.Id);
        var preview = await runner.RunAsync(target);
        Assert.Equal(RecoveryStatus.Preview, preview.Status);
        Assert.Equal(100, (await ai.AiQuotas.AsNoTracking().SingleAsync()).ReservedTokens);
        Assert.Equal(RecoveryStatus.Applied, (await runner.RunAsync(target, preview.Confirmation)).Status);
        var restored = await ai.AiQuotas.AsNoTracking().SingleAsync();
        Assert.Equal((20, 1m), (restored.ReservedTokens, restored.ReservedUsd));
        Assert.Equal(RecoveryStatus.NoChange, (await runner.RunAsync(target)).Status);

        var request = DataRequest.CreateDeletion(user.Id, now);
        request.CompleteDeletion(now);
        identity.DataRequests.Add(request);
        await identity.SaveChangesAsync();
        var deletion = new RecoveryTarget(RecoveryArea.Deletion, request.Id);
        Assert.Equal(RecoveryStatus.NeedsReview, (await runner.RunAsync(deletion)).Status);
        user.AnonymizeForDeletion(now);
        await identity.SaveChangesAsync();
        var plan = await runner.RunAsync(deletion);
        Assert.Equal(RecoveryStatus.Preview, plan.Status);
        Assert.True(await translation.TranslationEntries.AnyAsync());
        Assert.True(await content.UserLanguageStats.AnyAsync());
        Assert.Equal(RecoveryStatus.Applied, (await runner.RunAsync(deletion, plan.Confirmation)).Status);
        Assert.False(await translation.TranslationEntries.AnyAsync());
        Assert.False(await content.UserLanguageStats.AnyAsync());
        Assert.Equal(RecoveryStatus.NoChange, (await runner.RunAsync(deletion, plan.Confirmation)).Status);
    }

    [Fact]
    public async Task Recovery_tool_sends_one_plan_update_through_billing_outbox_and_identity_inbox()
    {
        var connection = _sqlContainer.GetConnectionString();
        await using var billing = new BillingDbContext(new DbContextOptionsBuilder<BillingDbContext>()
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name)).Options);
        await using var identity = RecoveryIdentity();
        await billing.Database.MigrateAsync();
        await identity.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var user = User.Register(Email.FromTrusted("billing-repair@example.org"), "hash", "Test", "en", "es");
        identity.Users.Add(user);
        await identity.SaveChangesAsync();
        identity.ChangeTracker.Clear();
        var subscription = Subscription.CreatePending(user.Id, "pro", BillingCycle.Monthly, BillingProviders.Stripe, "cs_recovery", now);
        subscription.Activate("sub_pending_legacy", now, now.AddMonths(1), now);
        billing.Subscriptions.Add(subscription);
        await billing.SaveChangesAsync();

        var runner = new RecoveryRunner(connection);
        var target = new RecoveryTarget(RecoveryArea.Billing, user.Id);
        Assert.Equal(RecoveryStatus.NeedsReview, (await runner.RunAsync(target)).Status);
        subscription.Activate("sub_recovery", now, now.AddMonths(1), now);
        await billing.SaveChangesAsync();
        var plan = await runner.RunAsync(target);
        Assert.Equal(RecoveryStatus.Preview, plan.Status);
        Assert.False(await billing.OutboxMessages.AnyAsync());
        Assert.Equal(RecoveryStatus.PendingDelivery, (await runner.RunAsync(target, plan.Confirmation)).Status);
        Assert.Equal(RecoveryStatus.PendingDelivery, (await runner.RunAsync(target, plan.Confirmation)).Status);
        Assert.Equal(1, await billing.OutboxMessages.CountAsync());
        Assert.Equal(user.PlanCode, (await identity.Users.AsNoTracking().SingleAsync()).PlanCode);

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new TestClock();
        var checker = new UserEntitlementChecker(identity, cache, clock: clock);
        var receiver = new UserBillingPlanSyncService(identity, clock, checker);
        var dispatcher = new BillingPlanDispatcher(billing, receiver, clock, NullLogger<BillingPlanDispatcher>.Instance);
        Assert.True(await dispatcher.TryDeliverAsync((await billing.PlanStates.SingleAsync()).LatestMessageId, default));
        Assert.Equal("pro", (await identity.Users.AsNoTracking().SingleAsync()).PlanCode);
        Assert.Equal(RecoveryStatus.NoChange, (await runner.RunAsync(target)).Status);
    }
}
