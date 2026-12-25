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

public sealed class RefreshAndLogoutHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Refresh_RotatesTokenAtomically_AndReplayRevokesEntireFamily()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"refresh-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        db.Roles.Add(Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName));

        var hasher = new AspNetPasswordHasherService();
        var user = User.Register(Email.FromTrusted("rotate@langlab.eu"), hasher.HashPassword("StrongPass123"), "Rotate", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        user.AssignRole(IdentityRoleIds.Student);
        user.ConfirmEmail(FixedNow);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var clock = new FixedClock(FixedNow);
        var repo = new SessionRepository(db);
        var crypto = new CryptoTokenService();
        var jwt = new JwtTokenService(Options.Create(new JwtOptions()), clock);

        var loginHandler = new LoginHandler(new LoginRequestValidator(), repo, hasher, crypto, jwt, clock);
        var refreshHandler = new RefreshSessionHandler(repo, crypto, jwt, clock);
        var logoutHandler = new LogoutHandler(repo, crypto, clock);

        var loginPair = Assert.IsType<AuthTokenPair>((await loginHandler.HandleAsync(new LoginRequest("rotate@langlab.eu", "StrongPass123"), "ua")).Value);

        // Rotate once -> gets new refresh token
        var rotatedPair = Assert.IsType<AuthTokenPair>((await refreshHandler.HandleAsync(loginPair.RawRefreshToken, "ua")).Value);
        Assert.NotEqual(loginPair.RawRefreshToken, rotatedPair.RawRefreshToken);

        // Replaying the old token MUST fail with RefreshTokenReused AND revoke the replacement token too!
        var replayFailure = Assert.IsType<DomainFailure>((await refreshHandler.HandleAsync(loginPair.RawRefreshToken, "attacker")).Value);
        var unauthorized = Assert.IsType<UnauthorizedFailure>(replayFailure.Value);
        Assert.Equal(IdentityErrorCodes.RefreshTokenReused, unauthorized.Code);

        // The legitimate rotated token in the same family is now revoked too
        Assert.True((await refreshHandler.HandleAsync(rotatedPair.RawRefreshToken, "ua")).Value is DomainFailure);

        // Logout is idempotent
        await logoutHandler.HandleAsync(rotatedPair.RawRefreshToken);
        await logoutHandler.HandleAsync(null);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
