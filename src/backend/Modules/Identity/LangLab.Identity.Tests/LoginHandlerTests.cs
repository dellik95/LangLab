using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class LoginHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Login_ActiveUserSucceeds_PendingAndBlockedRejected_AndLockoutTriggers429()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"login-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var studentRole = Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName);
        db.Roles.Add(studentRole);

        var hasher = new AspNetPasswordHasherService();
        var activeUser = User.Register(Email.FromTrusted("active@langlab.eu"), hasher.HashPassword("StrongPass123"), "Active", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        activeUser.AssignRole(IdentityRoleIds.Student);
        activeUser.ConfirmEmail(FixedNow);

        var pendingUser = User.Register(Email.FromTrusted("pending@langlab.eu"), hasher.HashPassword("StrongPass123"), "Pending", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        var blockedUser = User.Register(Email.FromTrusted("blocked@langlab.eu"), hasher.HashPassword("StrongPass123"), "Blocked", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        blockedUser.ConfirmEmail(FixedNow);
        blockedUser.Block();

        db.Users.AddRange(activeUser, pendingUser, blockedUser);
        await db.SaveChangesAsync();

        var clock = new FixedClock(FixedNow);
        var handler = new LoginHandler(
            new LoginRequestValidator(),
            new SessionRepository(db),
            hasher,
            new CryptoTokenService(),
            new JwtTokenService(Options.Create(new JwtOptions()), clock),
            clock);

        // Pending & blocked users cannot obtain a session
        Assert.True(await handler.HandleAsync(new LoginRequest("pending@langlab.eu", "StrongPass123"), "test") is DomainFailure);
        Assert.True(await handler.HandleAsync(new LoginRequest("blocked@langlab.eu", "StrongPass123"), "test") is DomainFailure);

        // Active user succeeds
        var okOutcome = await handler.HandleAsync(new LoginRequest("active@langlab.eu", "StrongPass123"), "test-browser");
        var pair = Assert.IsType<AuthTokenPair>(okOutcome.Value);
        Assert.False(string.IsNullOrWhiteSpace(pair.AccessToken));
        Assert.Contains(IdentityRoles.Student, pair.User.Roles);

        // Lockout after 5 failed attempts returns TooManyRequestsFailure (429)
        for (var i = 0; i < IdentityLimits.MaxFailedLoginAttempts; i++)
        {
            await handler.HandleAsync(new LoginRequest("active@langlab.eu", "WrongPass999"), "test");
        }

        var lockedOutcome = await handler.HandleAsync(new LoginRequest("active@langlab.eu", "StrongPass123"), "test");
        var failure = Assert.IsType<DomainFailure>(lockedOutcome.Value);
        var rateLimited = Assert.IsType<TooManyRequestsFailure>(failure.Value);
        Assert.Equal(IdentityErrorCodes.AccountLockedOut, rateLimited.Code);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
