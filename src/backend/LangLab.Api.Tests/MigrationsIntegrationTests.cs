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

            contentDb.Courses.Add(course);
            await contentDb.SaveChangesAsync();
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
}
