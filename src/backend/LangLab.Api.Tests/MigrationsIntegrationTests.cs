using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Domain.Constants;
using LangLab.Knowledge.Infrastructure.Persistence;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Localization;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Domain.Teams;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Teams;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Catalog;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Email;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Domain.Entities;
using LangLab.Notifications.Infrastructure.Email;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Repositories;
using LangLab.Speech.Domain.Constants;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed partial class MigrationsIntegrationTests : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer = TestContainers.CreateSqlServer();

    public Task InitializeAsync() => _sqlContainer.StartAsync();

    public Task DisposeAsync() => _sqlContainer.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrations_FromScratchAndRerun_AreIdempotentAndPreserveDataAndConstraints()
    {
        var connectionString = _sqlContainer.GetConnectionString();

        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name))
            .Options;

        var contentOptions = new DbContextOptionsBuilder<ContentDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
            .Options;

        await using (var identityDb = new IdentityDbContext(identityOptions))
        await using (var contentDb = new ContentDbContext(contentOptions))
        {
            await identityDb.Database.MigrateAsync();
            await contentDb.Database.MigrateAsync();

            // Intercept the command EF builds, including an identifier chosen at runtime.
            var foreignSchema = identityDb.Model.GetDefaultSchema();
            var foreignSql = $"SELECT TOP (0) 1 FROM [{foreignSchema}].[Roles]";
            var blocked = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(
                () => contentDb.Database.ExecuteSqlRawAsync(foreignSql));
            Assert.Contains("Use the owning module's contract", blocked.Message);

            var roles = await identityDb.Roles.AsNoTracking().OrderBy(r => r.Code).ToListAsync();
            Assert.Equal(6, roles.Count);
            Assert.Contains(roles, r => r.Code == IdentityRoles.Student);
            Assert.Contains(roles, r => r.Code == IdentityRoles.Administrator);

            var spanish = await contentDb.Languages.AsNoTracking().SingleOrDefaultAsync(l => l.Code == LanguageCode.FromTrusted(SpanishLanguageSeed.Code));
            Assert.NotNull(spanish);
            Assert.True(spanish.IsEnabled);

            var userEmail = Email.FromTrusted("student-migration-test@langlab.eu");
            var user = User.Register(userEmail, "hashed-password", "Migration Student", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
            user.AssignRole(IdentityRoleIds.Student);
            user.AssignRole(IdentityRoleIds.Administrator, RoleScopeType.Language, "es");
            identityDb.Users.Add(user);
            await identityDb.SaveChangesAsync();

            var hydrated = await identityDb.Users.AsNoTracking().Include(u => u.RoleAssignments)
                .ThenInclude(a => a.Role).SingleAsync(u => u.Id == user.Id);
            Assert.Equal(IdentityRoles.Student, Assert.Single(LoginHandler.ExtractRoles(hydrated)));
            Assert.Contains(hydrated.RoleAssignments, a => a.Role!.Code == IdentityRoles.Administrator && a.ScopeId == "es");

            var course = Course.Create(
                Slug.FromTrusted("spanish-a1-starter"),
                LanguageCode.FromTrusted(DefaultLocales.Spanish),
                DefaultLocales.Ukrainian,
                Level.FromTrusted(DefaultLocales.CefrScale, "A1"),
                "Spanish A1",
                "Starter course") switch
            {
                Course created => created,
                _ => throw new InvalidOperationException("Failed to create test course.")
            };

            course.Publish(true, course.Version);
            var module = (CourseModule)CourseModule.Create(course.Id, "Module", "", 1).Value!;
            module.Update("Module", "", PublicationStatus.Published, module.Version);
            contentDb.Courses.Add(course);
            contentDb.Modules.Add(module);
            var lessons = Enumerable.Range(1, 2).Select(index =>
            {
                var lesson = (Lesson)Lesson.Create(module.Id, Slug.FromTrusted($"lesson-{index}"),
                    "Lesson", "", "Theory", "Example", index).Value!;
                lesson.Update("Lesson", "", "Theory", "Example", index, PublicationStatus.Published, lesson.Version);
                return lesson;
            }).ToArray();
            contentDb.Lessons.AddRange(lessons);
            await contentDb.SaveChangesAsync();
            var path = await new LearningPathRepository(contentDb).GetPublishedPathsAsync(course.TargetLanguage);
            Assert.Equal(lessons.Select(l => l.Id), Assert.Single(Assert.Single(path).Modules).Lessons.Select(l => l.Id));
            await VerifyConcurrentProgressAsync(contentOptions, user.Id, lessons);
            await VerifyConcurrentAppendAsync(contentOptions, module.Id);
        }

        // Re-running migrations must be idempotent and preserve data
        await using (var identityDb = new IdentityDbContext(identityOptions))
        await using (var contentDb = new ContentDbContext(contentOptions))
        {
            await identityDb.Database.MigrateAsync();
            await contentDb.Database.MigrateAsync();

            Assert.Equal(6, await identityDb.Roles.CountAsync());
            Assert.Equal(1, await identityDb.Users.CountAsync());
            Assert.Equal(1, await contentDb.Languages.CountAsync());
            Assert.Equal(1, await contentDb.Courses.CountAsync());

            // Verify DB enforces uniqueness on NormalizedEmail
            var duplicateUser = User.Register(
                Email.FromTrusted("student-migration-test@langlab.eu"),
                "hashed-password-2",
                "Duplicate",
                DefaultLocales.Ukrainian,
                DefaultLocales.Spanish);
            identityDb.Users.Add(duplicateUser);
            await Assert.ThrowsAsync<DbUpdateException>(() => identityDb.SaveChangesAsync());
        }
    }

    private static async Task VerifyConcurrentAppendAsync(DbContextOptions<ContentDbContext> options, Guid moduleId)
    {
        await using var first = new ContentDbContext(options);
        await using var second = new ContentDbContext(options);

        async Task AppendAsync(ContentDbContext db, string slug)
        {
            var module = await db.Modules.Include(m => m.Lessons).SingleAsync(m => m.Id == moduleId);
            module.RecordLessonOrderChange();
            db.Lessons.Add((Lesson)Lesson.Create(moduleId, Slug.FromTrusted(slug), slug, "", "", "",
                module.Lessons.Count + 1).Value!);
        }
        await AppendAsync(first, "one");
        await AppendAsync(second, "two");
        await first.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal(1, await first.Lessons.CountAsync(l => l.ModuleId == moduleId && l.Position == 3));
    }

    [Fact]
    public async Task Concurrent_budget_reservations_release_only_their_own_resources()
    {
        var options = new DbContextOptionsBuilder<AiDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options;
        await using var check = new AiDbContext(options);
        await check.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        async Task<BudgetReservationResult> Reserve(string key, decimal amount)
        {
            await using var db = new AiDbContext(options);
            return await new AiRepository(db).TryReserveBudgetAsync(user, key, key, "test", "2026-12",
                50, amount, 500, 1m, "trace", now);
        }

        var attempts = await Task.WhenAll(Reserve("one", 0.6m), Reserve("two", 0.6m));
        var winner = Assert.Single(attempts, a => a.Status == BudgetReservationStatus.Reserved).Reservation!;
        Assert.Single(attempts, a => a.Status == BudgetReservationStatus.SpendCapExceeded);
        var neighbour = (await Reserve("three", 0.4m)).Reservation!;
        async Task Commit()
        {
            await using var db = new AiDbContext(options);
            Assert.True(await new AiRepository(db).CommitReservationAsync(winner.Id, 80, 0.7m, "{}", now));
        }
        async Task Release(Guid id)
        {
            await using var db = new AiDbContext(options);
            await new AiRepository(db).ReleaseReservationAsync(id, ReservationState.Failed, now);
        }

        await Task.WhenAll(Commit(), Commit());
        await Release(winner.Id);
        var quota = await check.AiQuotas.AsNoTracking().SingleAsync();
        Assert.Equal(0.7m, quota.SpentUsd);
        Assert.Equal(80, quota.UsedTokens);
        Assert.Equal(0.4m, quota.ReservedUsd);
        Assert.Equal(50, quota.ReservedTokens);
        await Task.WhenAll(Release(neighbour.Id), Release(neighbour.Id));
        Assert.False(await new AiRepository(check).CommitReservationAsync(neighbour.Id, 1, 0.1m, "{}", now));
        Assert.Equal(0m, (await check.AiQuotas.AsNoTracking().SingleAsync()).ReservedUsd);
    }

    [Fact]
    public async Task Concurrent_setting_updates_preserve_the_first_committed_value()
    {
        var options = new DbContextOptionsBuilder<IdentityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name)).Options;
        await using var first = new IdentityDbContext(options);
        await first.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var setting = SystemSetting.Create("test.setting", "General", "initial", false, now);
        first.SystemSettings.Add(setting);
        await first.SaveChangesAsync();

        await using var second = new IdentityDbContext(options);
        var stale = await second.SystemSettings.SingleAsync(s => s.Key == setting.Key);
        setting.UpdateValue("winner", Guid.NewGuid(), now);
        stale.UpdateValue("loser", Guid.NewGuid(), now);
        Assert.True(await new SystemOpsRepository(first).TrySaveChangesAsync(default));
        Assert.False(await new SystemOpsRepository(second).TrySaveChangesAsync(default));
        Assert.Equal("winner", (await second.SystemSettings.AsNoTracking().SingleAsync(s => s.Key == setting.Key)).TypedValue);
    }

    [Fact]
    public async Task Concurrent_reminder_edits_allow_one_writer_and_reject_a_stale_opt_in()
    {
        var options = new DbContextOptionsBuilder<NotificationsDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name)).Options;
        await using var check = new NotificationsDbContext(options);
        await check.Database.MigrateAsync();
        var now = new TestClock().UtcNow;
        var userId = Guid.NewGuid();
        var original = ReminderPreference.CreateDefault(userId, "UTC", now);
        check.ReminderPreferences.Add(original);
        await check.SaveChangesAsync();

        await using var first = new NotificationsDbContext(options);
        await using var second = new NotificationsDbContext(options);
        var a = await first.ReminderPreferences.SingleAsync(x => x.UserId == userId);
        var b = await second.ReminderPreferences.SingleAsync(x => x.UserId == userId);
        a.Update(true, false, "12:30", "UTC", "Mon", true, true, "22:00", "08:00", now);
        b.Update(true, false, "13:45", "UTC", "Tue", true, true, "22:00", "08:00", now);
        var results = await Task.WhenAll(
            new RemindersRepository(first).TryUpdatePreferenceAsync(a, now, default),
            new RemindersRepository(second).TryUpdatePreferenceAsync(b, now, default));
        Assert.Single(results, saved => saved);

        await check.Entry(original).ReloadAsync();
        var beforeUnsubscribe = original.UpdatedAtUtc;
        Assert.True(beforeUnsubscribe > now);
        original.UnsubscribeAllEmail(now);
        await check.SaveChangesAsync();
        Assert.False(await new RemindersRepository(first).TryUpdatePreferenceAsync(a, beforeUnsubscribe, default));
        await check.Entry(original).ReloadAsync();
        Assert.False(original.EmailEnabled);
    }

    [Fact]
    public async Task Concurrent_reminder_scheduling_and_consumers_claim_one_delivery()
    {
        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name)).Options;
        var notificationsOptions = new DbContextOptionsBuilder<NotificationsDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name)).Options;
        await using var identityCheck = new IdentityDbContext(identityOptions);
        await using var check = new NotificationsDbContext(notificationsOptions);
        await identityCheck.Database.MigrateAsync();
        await check.Database.MigrateAsync();
        var clock = new TestClock { UtcNow = new DateTimeOffset(2026, 12, 14, 19, 0, 0, TimeSpan.Zero) };
        var sender = new TestEmailSender();
        var user = User.Register(Email.FromTrusted("test@example.org"), "hash", "Test", "uk", "es");
        user.ConfirmEmail(clock.UtcNow);
        identityCheck.Users.Add(user);
        await identityCheck.SaveChangesAsync();
        var preference = ReminderPreference.CreateDefault(user.Id, "UTC", clock.UtcNow);
        check.ReminderPreferences.Add(preference);
        check.Entry(preference).Property(p => p.EmailEnabled).CurrentValue = true;
        await check.SaveChangesAsync();

        async Task Schedule()
        {
            await using var db = new NotificationsDbContext(notificationsOptions);
            await new RemindersRepository(db).EnqueueStudyReminderAsync(user.Id,
                DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), clock.UtcNow, default);
        }

        async Task Deliver()
        {
            await using var idDb = new IdentityDbContext(identityOptions);
            await using var db = new NotificationsDbContext(notificationsOptions);
            var processor = new NotificationsOutboxProcessor(db, sender, new NotificationRecipientReader(idDb),
                Options.Create(new PublicAppOptions { BaseUrl = "http://localhost:4200" }), clock,
                NullLogger<NotificationsOutboxProcessor>.Instance);
            await processor.ProcessPendingBatchAsync();
        }

        await Task.WhenAll(Schedule(), Schedule());
        await Task.WhenAll(Deliver(), Deliver());
        Assert.Equal(1, sender.Count);
        Assert.Equal(1, await check.ReminderDeliveries.CountAsync());
    }

    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow { get; init; } = DateTimeOffset.UtcNow;
    }

    private sealed class TestEmailSender : IEmailSender
    {
        public int Count;
        public Task SendAsync(TransactionalEmailMessage message, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Count);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Read_only_consistency_report_runs_on_all_ten_migrated_schemas()
    {
        var connection = _sqlContainer.GetConnectionString();
        await using var billing = new BillingDbContext(new DbContextOptionsBuilder<BillingDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name)).Options);
        await using var identity = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name)).Options);
        await using var notifications = new NotificationsDbContext(new DbContextOptionsBuilder<NotificationsDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(NotificationsSchema.MigrationsHistoryTable, NotificationsSchema.Name)).Options);
        await using var ai = new AiDbContext(new DbContextOptionsBuilder<AiDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options);
        await using var knowledge = new KnowledgeDbContext(new DbContextOptionsBuilder<KnowledgeDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(KnowledgeSchema.MigrationsHistoryTable, KnowledgeSchema.Name)).Options);
        await using var translation = new TranslationDbContext(new DbContextOptionsBuilder<TranslationDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(TranslationSchema.MigrationsHistoryTable, TranslationSchema.Name)).Options);
        await using var content = new ContentDbContext(new DbContextOptionsBuilder<ContentDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options);
        await using var placement = new PlacementDbContext(new DbContextOptionsBuilder<PlacementDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(PlacementSchema.MigrationsHistoryTable, PlacementSchema.Name)).Options);
        await using var speech = new SpeechDbContext(new DbContextOptionsBuilder<SpeechDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(SpeechSchema.MigrationsHistoryTable, SpeechSchema.Name)).Options);
        await using var community = new CommunityDbContext(new DbContextOptionsBuilder<CommunityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(CommunitySchema.MigrationsHistoryTable, CommunitySchema.Name)).Options);
        await billing.Database.MigrateAsync();
        await identity.Database.MigrateAsync();
        await notifications.Database.MigrateAsync();
        await ai.Database.MigrateAsync();
        await knowledge.Database.MigrateAsync();
        await translation.Database.MigrateAsync();
        await content.Database.MigrateAsync();
        await placement.Database.MigrateAsync();
        await speech.Database.MigrateAsync();
        await community.Database.MigrateAsync();
        foreach (DbContext module in new DbContext[] { billing, identity, notifications, ai, knowledge, translation, content, placement, speech, community })
        {
            var applied = (await module.Database.GetAppliedMigrationsAsync()).ToArray();
            Assert.NotEmpty(applied);
            Assert.Equal(module.Database.GetMigrations(), applied);
            await module.Database.MigrateAsync();
            Assert.Equal(applied, await module.Database.GetAppliedMigrationsAsync());
        }
        Assert.Equal(1, await billing.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM sys.sequences
            WHERE schema_id = SCHEMA_ID({BillingSchema.Name}) AND name = {BillingSchema.InvoiceNumberSequence}
            """).SingleAsync());
        var user = User.Register(Email.FromTrusted("audit@example.org"), "hash", "Test", "uk", "es");
        user.ChangePlan("pro");
        identity.Users.Add(user);
        await identity.SaveChangesAsync();

        var planState = BillingPlanState.ForUser(user.Id);
        planState.Advance(Guid.NewGuid(), []);
        billing.PlanStates.Add(planState);
        await billing.SaveChangesAsync();

        await identity.Database.OpenConnectionAsync();
        await using var command = identity.Database.GetDbConnection().CreateCommand();
        command.CommandText = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "ConsistencyReport.sql"));
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(user.Id, reader.GetGuid(reader.GetOrdinal("UserId")));
        Assert.Equal("free", reader.GetString(reader.GetOrdinal("BillingPlan")));
        Assert.False(await reader.ReadAsync());
        Assert.True(await reader.NextResultAsync());
        Assert.True(await reader.ReadAsync());
        Assert.Equal(planState.Revision, reader.GetInt64(reader.GetOrdinal("MaxPlanRevisionLag")));
        Assert.False(await reader.ReadAsync());
        while (await reader.NextResultAsync()) Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task Competing_invites_cannot_consume_the_same_last_seat()
    {
        var options = new DbContextOptionsBuilder<CommunityDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(_sqlContainer.GetConnectionString(), sql =>
                sql.MigrationsHistoryTable(CommunitySchema.MigrationsHistoryTable, CommunitySchema.Name)).Options;
        await using var db = new CommunityDbContext(options);
        await db.Database.MigrateAsync();
        var now = DateTimeOffset.UtcNow;
        var owner = Guid.NewGuid();
        var team = Team.Create(owner, "Test", "es", 2, null, now);
        db.Teams.Add(team);
        db.TeamMembers.Add(TeamMember.Create(team.Id, owner, "Owner", "owner@example.org", TeamRoles.Owner, now));
        var invites = new[] { "one", "two" }.Select(name =>
            TeamInvitation.Create(team.Id, $"{name}@example.org", name, owner, now, TimeSpan.FromDays(1))).ToArray();
        db.TeamInvitations.AddRange(invites);
        await db.SaveChangesAsync();

        await using var left = new CommunityDbContext(options);
        await using var right = new CommunityDbContext(options);
        var first = new TeamRepository(left);
        var second = new TeamRepository(right);
        var a = await first.FindTeamAsync(team.Id, default);
        var b = await second.FindTeamAsync(team.Id, default);
        var inviteA = await left.TeamInvitations.SingleAsync(i => i.Id == invites[0].Id);
        var inviteB = await right.TeamInvitations.SingleAsync(i => i.Id == invites[1].Id);
        var outcomes = await Task.WhenAll(
            first.TryAcceptInvitationAtomicallyAsync(inviteA, a!, Guid.NewGuid(), "One", inviteA.Email, now, default),
            second.TryAcceptInvitationAtomicallyAsync(inviteB, b!, Guid.NewGuid(), "Two", inviteB.Email, now, default));
        Assert.Single(outcomes, accepted => accepted);
        Assert.Equal(team.SeatLimit, await db.TeamMembers.CountAsync(m => m.RemovedAtUtc == null));
        Assert.Equal(1, await db.TeamInvitations.CountAsync(i => i.AcceptedAtUtc != null));
    }

    private static async Task VerifyConcurrentProgressAsync(
        DbContextOptions<ContentDbContext> options, Guid userId, Lesson[] lessons)
    {
        async Task CompleteAsync(Guid id)
        {
            await using var db = new ContentDbContext(options);
            var repo = new StudentProgressRepository(db);
            var writer = new LessonProgressWriter(repo, new StudentRewards(repo), new LearningContext(dailyGoalPoints: 50));
            var outcome = await writer.SaveAsync(userId,
                new LessonChange(id, 100, true, 180, "quiz", "{}", id.ToString()), default);
            Assert.IsType<LessonWriteResult>(outcome.Value);
        }

        await Task.WhenAll(CompleteAsync(lessons[0].Id), CompleteAsync(lessons[1].Id), CompleteAsync(lessons[0].Id));
        await using var check = new ContentDbContext(options);
        var stats = await check.UserLanguageStats.SingleAsync(x => x.UserId == userId);
        Assert.Equal(360, stats.TotalStudySeconds);
        Assert.Equal(2, stats.CompletedLessonsCount);
        Assert.Equal(2 * XpRulesV1.LessonCompletedXp + XpRulesV1.DailyGoalMetXp, stats.TotalXp);
        Assert.Equal(3, await check.XpTransactions.CountAsync(x => x.UserId == userId));
        await VerifySearchVisibilityAsync(check, lessons[0].Id);
    }

    private static async Task VerifySearchVisibilityAsync(ContentDbContext content, Guid lessonId)
    {
        var connection = content.Database.GetConnectionString()!;
        await using var ai = new KnowledgeDbContext(new DbContextOptionsBuilder<KnowledgeDbContext>().AddInterceptors(new ModuleCommandGuard())
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable(KnowledgeSchema.MigrationsHistoryTable, KnowledgeSchema.Name)).Options);
        await ai.Database.MigrateAsync();
        var catalog = new CatalogOperations(content);
        var search = new KnowledgeSearchReader(ai, catalog);
        var knowledge = new KnowledgeRepository(ai);
        var reindex = new KnowledgeReindexHandler(catalog, knowledge, new TestClock());
        await reindex.HandleAsync(default);
        var chunk = await ai.KnowledgeChunks.SingleAsync(c => c.LessonId == lessonId && c.IsActive);
        Assert.Single(await search.ResolveAsync([chunk.Id], chunk.TargetLanguage, false, 1, default));
        var lesson = await content.Lessons.SingleAsync(l => l.Id == lessonId);
        var longTheory = "Railway theory. " + string.Concat(Enumerable.Repeat("Travel vocabulary. ", 120)) + "Hotel reception.";
        lesson.Update("Lesson", "", longTheory, "Example", lesson.Position, PublicationStatus.Published, lesson.Version);
        await content.SaveChangesAsync();
        Assert.Empty(await search.ResolveAsync([chunk.Id], chunk.TargetLanguage, false, 1, default));
        await reindex.HandleAsync(default);
        Assert.NotEmpty(await search.FullTextAsync("theory", chunk.TargetLanguage, false, 10, default));
        var acrossChunks = await search.FullTextAsync("railway reception", chunk.TargetLanguage, false, 10, default);
        var combined = Assert.Single(acrossChunks, hit => hit.LessonId == lessonId);
        Assert.Equal(2, combined.Score);
        var module = await content.Modules.SingleAsync(m => m.Id == lesson.ModuleId);
        module.Archive();
        await content.SaveChangesAsync();
        Assert.Empty(await search.FullTextAsync("theory", chunk.TargetLanguage, false, 10, default));
        Assert.Equal(2, await content.LessonProgresses.CountAsync());
        await reindex.HandleAsync(default);
        Assert.False(await ai.KnowledgeChunks.AnyAsync(c => c.IsActive));
    }
}
