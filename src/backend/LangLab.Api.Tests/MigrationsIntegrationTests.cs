using LangLab.Content.Application.Progress;
using LangLab.Content.Infrastructure.Repositories;
using LangLab.Content.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class MigrationsIntegrationTests : IAsyncLifetime
{
    private const string SqlServerImage = "mcr.microsoft.com/mssql/server:2022-latest";
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder(SqlServerImage).Build();

    public Task InitializeAsync() => _sqlContainer.StartAsync();

    public Task DisposeAsync() => _sqlContainer.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrations_FromScratchAndRerun_AreIdempotentAndPreserveDataAndConstraints()
    {
        var connectionString = _sqlContainer.GetConnectionString();

        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name))
            .Options;

        var contentOptions = new DbContextOptionsBuilder<ContentDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name))
            .Options;

        await using (var identityDb = new IdentityDbContext(identityOptions))
        await using (var contentDb = new ContentDbContext(contentOptions))
        {
            await identityDb.Database.MigrateAsync();
            await contentDb.Database.MigrateAsync();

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
            identityDb.Users.Add(user);
            await identityDb.SaveChangesAsync();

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
            await VerifyConcurrentProgressAsync(contentOptions, user.Id, lessons);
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

    private static async Task VerifyConcurrentProgressAsync(
        DbContextOptions<ContentDbContext> options, Guid userId, Lesson[] lessons)
    {
        async Task CompleteAsync(Guid id)
        {
            await using var db = new ContentDbContext(options);
            var repo = new StudentProgressRepository(db);
            var writer = new LessonProgressWriter(repo, new StudentRewards(repo));
            var outcome = await writer.SaveAsync(userId,
                new LessonChange(id, 100, true, 180, "quiz", "{}", id.ToString()),
                new StudentLearningPreferences("UTC", "es", 5), default);
            Assert.IsType<LessonWriteResult>(outcome.Value);
        }

        await Task.WhenAll(CompleteAsync(lessons[0].Id), CompleteAsync(lessons[1].Id), CompleteAsync(lessons[0].Id));
        await using var check = new ContentDbContext(options);
        var stats = await check.UserLanguageStats.SingleAsync(x => x.UserId == userId);
        Assert.Equal(360, stats.TotalStudySeconds);
        Assert.Equal(2, stats.CompletedLessonsCount);
        Assert.Equal(2 * XpRulesV1.LessonCompletedXp + XpRulesV1.DailyGoalMetXp, stats.TotalXp);
        Assert.Equal(3, await check.XpTransactions.CountAsync(x => x.UserId == userId));
    }
}
