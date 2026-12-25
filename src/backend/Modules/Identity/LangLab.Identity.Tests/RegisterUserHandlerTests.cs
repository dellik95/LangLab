using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class RegisterUserHandlerTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_ValidRequest_CreatesPendingUserWithConsentsTokenAndOutboxMessage()
    {
        var repo = new InMemoryRegistrationRepository();
        var handler = CreateHandler(repo);

        var outcome = await handler.HandleAsync(
            new RegisterUserRequest(
                "  Olena@LangLab.EU ",
                "StrongPass123",
                "Olena",
                DefaultLocales.Ukrainian,
                LegalDocumentVersions.CurrentPrivacyVersion,
                LegalDocumentVersions.CurrentTermsVersion,
                true),
            "127.0.0.1");

        var response = outcome switch
        {
            RegisterAcceptedResponse r => r,
            DomainFailure f => throw new Xunit.Sdk.XunitException($"Unexpected failure: {f}")
        };

        Assert.Equal(RegisterUserHandler.AcceptedStatus, response.Status);
        var saved = Assert.Single(repo.Users);
        Assert.Equal("olena@langlab.eu", saved.Email);
        Assert.Equal(UserStatus.Pending, saved.Status);
        Assert.Equal(2, saved.Consents.Count);
        Assert.Single(repo.Tokens);
        Assert.Equal(SecurityTokenPurpose.VerifyEmail, repo.Tokens[0].Purpose);
        Assert.Single(repo.OutboxTypes);
        Assert.Equal(OutboxMessageTypes.ActivationEmail, repo.OutboxTypes[0]);
    }

    [Fact]
    public async Task HandleAsync_ExistingEmail_ReturnsNeutralAcceptedWithoutCreatingDuplicate()
    {
        var repo = new InMemoryRegistrationRepository();
        var handler = CreateHandler(repo);
        var request = new RegisterUserRequest(
            "existing@langlab.eu",
            "StrongPass123",
            "Existing User",
            DefaultLocales.English,
            LegalDocumentVersions.CurrentPrivacyVersion,
            LegalDocumentVersions.CurrentTermsVersion,
            true);

        await handler.HandleAsync(request, "127.0.0.1");
        var secondOutcome = await handler.HandleAsync(request, "127.0.0.1");

        Assert.True(secondOutcome is RegisterAcceptedResponse);
        Assert.Single(repo.Users);
    }

    [Fact]
    public async Task HandleAsync_WeakPasswordOrMissingConsent_ReturnsFieldValidationErrors()
    {
        var repo = new InMemoryRegistrationRepository();
        var handler = CreateHandler(repo);

        var outcome = await handler.HandleAsync(
            new RegisterUserRequest(
                "weak@langlab.eu",
                "short",
                "Weak User",
                DefaultLocales.Ukrainian,
                "outdated",
                "outdated",
                false),
            "127.0.0.1");

        var failure = outcome switch
        {
            RegisterAcceptedResponse => throw new Xunit.Sdk.XunitException("Expected ValidationFailure."),
            DomainFailure f => f switch
            {
                ValidationFailure vf => vf,
                _ => throw new Xunit.Sdk.XunitException($"Expected ValidationFailure, got {f}")
            }
        };

        Assert.Contains(FieldNames.Password, failure.FieldErrors.Keys);
        Assert.Contains("acceptedPrivacyVersion", failure.FieldErrors.Keys);
        Assert.Contains("confirmedMinimumAge", failure.FieldErrors.Keys);
        Assert.Empty(repo.Users);
    }

    [Fact]
    public async Task HandleAsync_EmailVerificationDisabled_ActivatesUserImmediatelyWithoutTokenOrOutbox()
    {
        var repo = new InMemoryRegistrationRepository();
        var handler = CreateHandler(repo, new RegistrationPolicy { RequireEmailVerification = false });

        var outcome = await handler.HandleAsync(
            new RegisterUserRequest(
                "instant@langlab.eu",
                "StrongPass123",
                "Instant User",
                DefaultLocales.Ukrainian,
                LegalDocumentVersions.CurrentPrivacyVersion,
                LegalDocumentVersions.CurrentTermsVersion,
                true),
            "127.0.0.1");

        var response = outcome switch
        {
            RegisterAcceptedResponse r => r,
            DomainFailure f => throw new Xunit.Sdk.XunitException($"Unexpected failure: {f}")
        };

        Assert.Equal(RegisterUserHandler.ActivatedStatus, response.Status);
        var saved = Assert.Single(repo.Users);
        Assert.Equal(UserStatus.Active, saved.Status);
        Assert.Equal(FixedNow, saved.EmailConfirmedAtUtc);
        Assert.Empty(repo.Tokens);
        Assert.Empty(repo.OutboxTypes);
    }

    private static RegisterUserHandler CreateHandler(
        InMemoryRegistrationRepository repo,
        RegistrationPolicy? policy = null) =>
        new(
            new RegisterUserRequestValidator(),
            repo,
            new StubPasswordHasher(),
            new StubTokenService(),
            new StubClock(FixedNow),
            policy);

    private sealed class StubClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class StubPasswordHasher : IPasswordHasherService
    {
        public string HashPassword(string password) => $"HASH:{password}";
        public bool VerifyPassword(string passwordHash, string providedPassword) => passwordHash == $"HASH:{providedPassword}";
    }

    private sealed class StubTokenService : ICryptoTokenService
    {
        private int _counter;
        public string GenerateOpaqueToken() => $"opaque-token-{++_counter}";
        public string ComputeSha256Hex(string rawValue) => $"sha256:{rawValue}";
    }

    private sealed class InMemoryRegistrationRepository : IRegistrationRepository
    {
        public List<User> Users { get; } = [];
        public List<SecurityToken> Tokens { get; } = [];
        public List<string> OutboxTypes { get; } = [];

        public Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.NormalizedEmail == normalizedEmail));

        public Task<bool> TryPersistNewUserAsync(User user, CancellationToken cancellationToken = default)
        {
            if (Users.Any(u => u.NormalizedEmail == user.NormalizedEmail))
            {
                return Task.FromResult(false);
            }

            Users.Add(user);
            return Task.FromResult(true);
        }

        public Task<bool> TryPersistNewUserWithOutboxAsync(
            User user,
            SecurityToken verificationToken,
            string outboxType,
            string outboxPayloadJson,
            string dedupeKey,
            DateTimeOffset occurredAtUtc,
            CancellationToken cancellationToken = default)
        {
            if (Users.Any(u => u.NormalizedEmail == user.NormalizedEmail))
            {
                return Task.FromResult(false);
            }

            Users.Add(user);
            Tokens.Add(verificationToken);
            OutboxTypes.Add(outboxType);
            return Task.FromResult(true);
        }
    }
}
