using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Identity.Application.Features.Privacy;
using LangLab.BuildingBlocks.Observability;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Community.Domain.Leaderboards;
using LangLab.Community.Domain.Teams;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Retention;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Infrastructure.Retention;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Retention;
using LangLab.Identity.Infrastructure.Security;
using LangLab.Notifications.Domain.Entities;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Retention;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class PrivacyAndTelemetryTests
{
    [Fact]
    public async Task Deletion_removes_owned_mail_and_cannot_be_undone_by_an_old_activation()
    {
        var now = DateTimeOffset.UtcNow;
        var (identity, content, ai, _, _, _, _) = CreateHarness(now);
        await using var identityScope = identity;
        await using var contentScope = content;
        await using var aiScope = ai;
        var user = User.Register(Email.FromTrusted("test@example.com"), "hash", "Test", "uk", "es");
        identity.Add(user);
        var other = Guid.NewGuid();
        foreach (var id in new[] { user.Id, other })
        {
            identity.OutboxMessages.Add(new OutboxMessage
            {
                Type = OutboxMessageTypes.ActivationEmail, PayloadJson = "{}", OccurredAtUtc = now,
                DedupeKey = OutboxMessageTypes.ActivationPrefix(id) + "test"
            });
        }
        await identity.SaveChangesAsync();

        var handler = new IdentityDataRetentionHandler(identity);
        var request = Guid.NewGuid();
        var result = await handler.DeleteOrAnonymizeUserDataAsync(request, user.Id, now);
        Assert.Equal(result, await handler.DeleteOrAnonymizeUserDataAsync(request, user.Id, now));
        Assert.Equal(OutboxMessageTypes.ActivationPrefix(other) + "test", (await identity.OutboxMessages.SingleAsync()).DedupeKey);
        var deleted = await identity.Users.SingleAsync(u => u.Id == user.Id);
        deleted.ConfirmEmail(now);
        deleted.Block();
        Assert.Equal(UserStatus.Deleted, deleted.Status);
    }

    [Fact]
    public async Task EarlierReceipts_ExpandCoverageOnce_AndPreserveAnotherLearner()
    {
        var now = DateTimeOffset.UtcNow;
        var (identity, content, ai, _, _, _, _) = CreateHarness(now);
        await using var community = new CommunityDbContext(new DbContextOptionsBuilder<CommunityDbContext>()
            .UseInMemoryDatabase($"cm_{Guid.NewGuid():N}").Options);
        await using var notifications = new NotificationsDbContext(new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseInMemoryDatabase($"nt_{Guid.NewGuid():N}").Options);
        await using var identityScope = identity;
        await using var contentScope = content;
        await using var aiScope = ai;
        var request = Guid.NewGuid();
        var user = Guid.NewGuid();
        var other = Guid.NewGuid();
        var team = Guid.NewGuid();
        content.Add(new DeletionReceipt(request, 5, 0));
        community.Add(new DeletionReceipt(request, 2, 0));
        notifications.Add(new DeletionReceipt(request, 1, 0));
        ai.Add(new DeletionReceipt(request, 3, 0));
        foreach (var owner in new[] { user, other })
        {
            community.TeamMembers.Add(TeamMember.Create(team, owner, "Test", $"{owner:N}@example.org", "Member", now));
            content.OfflineSyncEvents.Add(OfflineSyncEvent.Create(owner, owner.ToString(), Guid.NewGuid(), "lesson_progress", "Applied", null, now));
            community.LeaderboardOptIns.Add(LeaderboardOptIn.Create(owner, "es", true, "student", now));
            notifications.ReminderPreferences.Add(ReminderPreference.CreateDefault(owner, "UTC", now));
            var parent = AgentWorkflowRun.Start(owner, "parent", "practice", "es", 100, "trace", now);
            var child = AgentWorkflowRun.Start(owner, "child", "practice", "es", 100, "trace", now, parent.Id);
            child.Complete("Completed", "[]", 10, now);
            ai.AddRange(parent, child);
        }
        await content.SaveChangesAsync();
        await community.SaveChangesAsync();
        await notifications.SaveChangesAsync();
        await ai.SaveChangesAsync();
        foreach (var handler in new IDataRetentionHandler[]
        {
            new ContentDataRetentionHandler(content),
            new CommunityDataRetentionHandler(community),
            new NotificationsDataRetentionHandler(notifications),
            new AiDataRetentionHandler(ai)
        })
        {
            var first = await handler.DeleteOrAnonymizeUserDataAsync(request, user, now);
            Assert.Equal(first, await handler.DeleteOrAnonymizeUserDataAsync(request, user, now));
        }
        content.ChangeTracker.Clear();
        community.ChangeTracker.Clear();
        notifications.ChangeTracker.Clear();
        ai.ChangeTracker.Clear();
        Assert.Equal(other, (await community.TeamMembers.SingleAsync()).UserId);
        Assert.Equal(other, (await content.OfflineSyncEvents.SingleAsync()).UserId);
        Assert.Equal(other, (await community.LeaderboardOptIns.SingleAsync()).UserId);
        Assert.Equal(other, (await notifications.ReminderPreferences.SingleAsync()).UserId);
        Assert.Equal(2, await ai.AgentWorkflowRuns.CountAsync());
        Assert.All(await ai.AgentWorkflowRuns.ToListAsync(), x => Assert.Equal(other, x.UserId));
        Assert.Equal(6, (await content.Set<DeletionReceipt>().SingleAsync()).RecordsDeleted);
        Assert.Equal(4, (await community.Set<DeletionReceipt>().SingleAsync()).RecordsDeleted);
        Assert.Equal(2, (await notifications.Set<DeletionReceipt>().SingleAsync()).RecordsDeleted);
        Assert.Equal(5, (await ai.Set<DeletionReceipt>().SingleAsync()).RecordsDeleted);
    }

    private sealed class TestClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private static (IdentityDbContext IdentityDb, ContentDbContext ContentDb, AiDbContext AiDb, TranslationDbContext TranslationDb, TestClock Clock, PrivacyDataRequestService Service, DataRetentionCoordinator Coordinator) CreateHarness(DateTimeOffset startUtc)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var identityDb = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>().UseInMemoryDatabase($"id_{suffix}").Options);
        var contentDb = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>().UseInMemoryDatabase($"ct_{suffix}").Options);
        var aiDb = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>().UseInMemoryDatabase($"ai_{suffix}").Options);
        var trDb = new TranslationDbContext(new DbContextOptionsBuilder<TranslationDbContext>().UseInMemoryDatabase($"tr_{suffix}").Options);

        var clock = new TestClock(startUtc);
        var policy = Options.Create(new DataRetentionPolicyOptions());
        IDataRetentionHandler[] handlers =
        [
            new IdentityDataRetentionHandler(identityDb),
            new ContentDataRetentionHandler(contentDb),
            new AiDataRetentionHandler(aiDb),
            new TranslationDataRetentionHandler(trDb)
        ];

        var service = new PrivacyDataRequestService(
            new PrivacyRequestRepository(identityDb),
            handlers,
            new AspNetPasswordHasherService(),
            policy,
            clock,
            NullLogger<PrivacyDataRequestService>.Instance);

        var coordinator = new DataRetentionCoordinator(
            handlers,
            policy,
            clock,
            NullLogger<DataRetentionCoordinator>.Instance);

        return (identityDb, contentDb, aiDb, trDb, clock, service, coordinator);
    }

    [Fact]
    public async Task ExportRequest_OwnerCanDownload_OtherAccountBlocked_AndExpiresAfter7Days()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var (identityDb, _, _, aiDb, clock, service, _) = CreateHarness(now);

        var hasher = new AspNetPasswordHasherService();
        var alice = User.Register((Email)Email.Create("alice@langlab.local").Value!, hasher.HashPassword("StrongPass123!"), "Alice", "uk", "es");
        alice.ConfirmEmail(now);
        var bob = User.Register((Email)Email.Create("bob@langlab.local").Value!, hasher.HashPassword("StrongPass123!"), "Bob", "en", "es");
        bob.ConfirmEmail(now);

        identityDb.Users.AddRange(alice, bob);
        await identityDb.SaveChangesAsync();

        aiDb.TranslationEntries.Add(TranslationEntry.Create(
            alice.Id, "req-alice-1", "uk", "es", "uk", "A1", "Привіт", "¡Hola!", "{}", "trace-1", now));
        aiDb.TranslationEntries.Add(TranslationEntry.Create(
            bob.Id, "req-bob-1", "en", "es", "en", "A1", "Secret Bob text", "¡Secreto!", "{}", "trace-2", now));
        await aiDb.SaveChangesAsync();

        var (created, err, status) = await service.CreateAsync(alice.Id, new CreateDataRequestInput(DataRequestType.Export), "trace-exp");
        Assert.Equal(PrivacyResultKind.Created, status);
        Assert.Null(err);
        Assert.NotNull(created);
        Assert.NotNull(created.DownloadUrl);

        // 1. Owner downloads JSON containing ONLY own data (never Bob's!)
        var token = created.DownloadUrl!.Split("token=")[1];
        var dl = await service.DownloadExportAsync(alice.Id, created.Id, token);
        Assert.Equal(PrivacyResultKind.Completed, dl.Kind);
        Assert.Contains("alice@langlab.local", dl.PayloadJson);
        Assert.Contains("Привіт", dl.PayloadJson);
        Assert.DoesNotContain("Secret Bob text", dl.PayloadJson);

        // 2. Other account (Bob) cannot read or download Alice's request
        Assert.Null(await service.GetOwnByIdAsync(bob.Id, created.Id));
        var bobDl = await service.DownloadExportAsync(bob.Id, created.Id, token);
        Assert.Equal(PrivacyResultKind.Missing, bobDl.Kind);

        // 3. After 7 days, link returns 410 Gone
        clock.UtcNow = now.AddDays(8);
        var expiredDl = await service.DownloadExportAsync(alice.Id, created.Id, token);
        Assert.Equal(PrivacyResultKind.Expired, expiredDl.Kind);
    }

    [Fact]
    public async Task AccountDeletion_RequiresPassword_AnonymizesAllModules_AndReRunningIsIdempotent()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var (identityDb, _, _, aiDb, _, service, coordinator) = CreateHarness(now);

        var hasher = new AspNetPasswordHasherService();
        var user = User.Register((Email)Email.Create("delete-me@langlab.local").Value!, hasher.HashPassword("CorrectPass123!"), "DeleteMe", "uk", "es");
        user.ConfirmEmail(now);
        identityDb.Users.Add(user);
        await identityDb.SaveChangesAsync();

        aiDb.TranslationEntries.Add(TranslationEntry.Create(
            user.Id, "req-del-1", "uk", "es", "uk", "A1", "Текст", "Texto", "{}", "trace-del", now));
        await aiDb.SaveChangesAsync();

        // Wrong password rejected
        var (badRes, _, badCode) = await service.CreateAsync(user.Id, new CreateDataRequestInput(DataRequestType.Delete, "WrongPass"), "trace-1");
        Assert.Null(badRes);
        Assert.Equal(PrivacyResultKind.Invalid, badCode);

        // Correct password deletes & anonymizes
        var (okRes, _, okCode) = await service.CreateAsync(user.Id, new CreateDataRequestInput(DataRequestType.Delete, "CorrectPass123!"), "trace-2");
        Assert.NotNull(okRes);
        Assert.Equal(PrivacyResultKind.Completed, okCode);

        var dbUser = await identityDb.Users.Include(u => u.Profile).SingleAsync(u => u.Id == user.Id);
        Assert.Equal(UserStatus.Deleted, dbUser.Status);
        Assert.Contains("@anonymized.langlab.local", dbUser.Email);
        Assert.Empty(await aiDb.TranslationEntries.Where(t => t.UserId == user.Id).ToListAsync());

        // Re-running background purge or deletion never resurrects profile or creates duplicate records
        await coordinator.RunPurgeCycleAsync(now.AddDays(10));
        var dbUserAfter = await identityDb.Users.SingleAsync(u => u.Id == user.Id);
        Assert.Equal(UserStatus.Deleted, dbUserAfter.Status);
    }

    [Fact]
    public async Task DataRetentionPurge_RemovesOnlyExpiredRecords_AndIsIdempotent()
    {
        var now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var (identityDb, _, _, aiDb, _, _, coordinator) = CreateHarness(now);
        var uid = Guid.NewGuid();

        // Expired translation (>180 days) vs active translation (10 days)
        aiDb.TranslationEntries.Add(TranslationEntry.Create(
            uid, "old-1", "uk", "es", "uk", "A1", "Old", "Viejo", "{}", "t-old", now.AddDays(-200)));
        aiDb.TranslationEntries.Add(TranslationEntry.Create(
            uid, "new-1", "uk", "es", "uk", "A1", "New", "Nuevo", "{}", "t-new", now.AddDays(-10)));
        await aiDb.SaveChangesAsync();

        // Expired export archive (>7 days) vs fresh export archive
        var oldExport = DataRequest.CreateExport(uid, "tok-old", "{\"data\":1}", now.AddDays(-10), retentionDays: 7);
        var freshExport = DataRequest.CreateExport(uid, "tok-new", "{\"data\":2}", now.AddDays(-1), retentionDays: 7);
        identityDb.DataRequests.AddRange(oldExport, freshExport);
        await identityDb.SaveChangesAsync();

        var firstRun = await coordinator.RunPurgeCycleAsync(now);
        Assert.Equal(1, firstRun.Single(r => r.ModuleName == "Translation").RecordsDeleted);
        Assert.Equal(1, firstRun.Single(r => r.ModuleName == "Identity").RecordsAnonymized);

        Assert.Single(await aiDb.TranslationEntries.ToListAsync());
        Assert.Equal("new-1", (await aiDb.TranslationEntries.SingleAsync()).RequestId);

        var refreshedOld = await identityDb.DataRequests.SingleAsync(r => r.Id == oldExport.Id);
        Assert.Equal(DataRequestStatus.Expired, refreshedOld.Status);
        Assert.Null(refreshedOld.PayloadJson);

        // Idempotent second run deletes 0 and does not fail
        var secondRun = await coordinator.RunPurgeCycleAsync(now);
        Assert.All(secondRun, r => Assert.Equal(0, r.RecordsDeleted + r.RecordsAnonymized));
    }

    [Fact]
    public void PrivacyLogSanitizer_RedactsSecretsAndJwts()
    {
        var raw = "Authorization=Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjMifQ.abc123def456 password=MySecret123! apiKey=sk-999";
        var scrubbed = PrivacyLogSanitizer.Sanitize(raw);

        Assert.DoesNotContain("MySecret123!", scrubbed);
        Assert.DoesNotContain("sk-999", scrubbed);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9", scrubbed);
        Assert.Contains("[REDACTED]", scrubbed);
    }
}
