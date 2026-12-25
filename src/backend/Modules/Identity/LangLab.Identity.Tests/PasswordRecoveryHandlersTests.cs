using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Features.PasswordRecovery;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class PasswordRecoveryHandlersTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ResetPassword_UpdatesPassword_IncrementsVersion_RevokesAllSessions_AndPreventsReplay()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"reset-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var hasher = new AspNetPasswordHasherService();
        var crypto = new CryptoTokenService();

        var user = User.Register(Email.FromTrusted("recover@langlab.eu"), hasher.HashPassword("OldPassword123"), "Recover", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        user.ConfirmEmail(FixedNow);
        var oldSession = RefreshSession.Create(user.Id, Guid.CreateVersion7(), "old-session-hash", FixedNow.AddDays(7), "browser-1", FixedNow);
        const string rawResetToken = "reset-secret-token";
        var resetToken = SecurityToken.Create(user.Id, SecurityTokenPurpose.ResetPassword, crypto.ComputeSha256Hex(rawResetToken), FixedNow.AddHours(2));

        db.Users.Add(user);
        db.RefreshSessions.Add(oldSession);
        db.SecurityTokens.Add(resetToken);
        await db.SaveChangesAsync();

        var handler = new ResetPasswordHandler(
            new ResetPasswordRequestValidator(),
            new PasswordRecoveryRepository(db),
            hasher,
            crypto,
            new FixedClock(FixedNow));

        var okOutcome = await handler.HandleAsync(new ResetPasswordRequest(rawResetToken, "NewStrongPass999"), "trace-1");
        Assert.IsType<ResetPasswordResponse>(okOutcome.Value);

        var reloadedUser = await db.Users.SingleAsync();
        Assert.True(hasher.VerifyPassword(reloadedUser.PasswordHash, "NewStrongPass999"));
        Assert.Equal(2, reloadedUser.CredentialsVersion);
        Assert.True((await db.RefreshSessions.SingleAsync()).IsRevoked);

        // Replay of consumed token MUST fail
        var replay = await handler.HandleAsync(new ResetPasswordRequest(rawResetToken, "AnotherStrong999"), "trace-2");
        Assert.IsType<DomainFailure>(replay.Value);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
