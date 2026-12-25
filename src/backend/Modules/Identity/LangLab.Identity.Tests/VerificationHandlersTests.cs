using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Application.Features.Verification;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class VerificationHandlersTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task VerifyEmail_ValidTokenActivatesUser_AndReplayOrResetPurposeFails()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"verify-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var user = User.Register(Email.FromTrusted("verify@langlab.eu"), "hash", "Olena", DefaultLocales.Ukrainian, DefaultLocales.Spanish);
        var verifyToken = SecurityToken.Create(user.Id, SecurityTokenPurpose.VerifyEmail, "sha256:valid-token", FixedNow.AddHours(24));
        var resetToken = SecurityToken.Create(user.Id, SecurityTokenPurpose.ResetPassword, "sha256:reset-token", FixedNow.AddHours(2));
        var expiredToken = SecurityToken.Create(user.Id, SecurityTokenPurpose.VerifyEmail, "sha256:expired-token", FixedNow.AddMinutes(-5));

        db.Users.Add(user);
        db.SecurityTokens.AddRange(verifyToken, resetToken, expiredToken);
        await db.SaveChangesAsync();

        var handler = new VerifyEmailHandler(
            new VerificationRepository(db),
            new StubCrypto(),
            new FixedClock(FixedNow));

        // Password reset token must NOT confirm email
        Assert.True(await handler.HandleAsync(new VerifyEmailRequest("reset-token")) is DomainFailure);

        // Expired token must fail
        Assert.True(await handler.HandleAsync(new VerifyEmailRequest("expired-token")) is DomainFailure);

        // Valid token activates account
        var okOutcome = await handler.HandleAsync(new VerifyEmailRequest("valid-token"));
        Assert.True(okOutcome is VerifyEmailResponse);
        Assert.Equal(UserStatus.Active, (await db.Users.SingleAsync()).Status);

        // Replay of same token must fail
        Assert.True(await handler.HandleAsync(new VerifyEmailRequest("valid-token")) is DomainFailure);
    }

    [Fact]
    public async Task ResendVerification_IsNeutralForUnknownEmails()
    {
        var dbOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase($"resend-test-{Guid.NewGuid()}")
            .Options;

        await using var db = new IdentityDbContext(dbOptions);
        var handler = new ResendVerificationHandler(
            new VerificationRepository(db),
            new StubCrypto(),
            new FixedClock(FixedNow));

        var outcome = await handler.HandleAsync(new ResendVerificationRequest("nobody@langlab.eu"));
        Assert.True(outcome is RegisterAcceptedResponse);
        Assert.Empty(db.OutboxMessages);
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class StubCrypto : ICryptoTokenService
    {
        public string GenerateOpaqueToken() => "new-token";
        public string ComputeSha256Hex(string rawValue) => $"sha256:{rawValue}";
    }
}
