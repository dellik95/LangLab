using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Verification;

public sealed record VerifyEmailRequest(string Token);
public sealed record VerifyEmailResponse(string Status, string Message);
public sealed record ResendVerificationRequest(string Email);

public interface IVerificationRepository
{
    Task<(SecurityToken Token, User User)?> FindVerificationTokenWithUserAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<User?> FindPendingUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task SaveVerificationAsync(CancellationToken cancellationToken = default);
    Task ReplaceVerificationTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}

public sealed class VerifyEmailHandler(
    IVerificationRepository repository,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public const string VerifiedStatus = "Verified";

    public async Task<Outcome<VerifyEmailResponse>> HandleAsync(
        VerifyEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Token,
                "Verification token is required.",
                IdentityErrorCodes.TokenInvalidOrExpired);
        }

        var tokenHash = cryptoTokenService.ComputeSha256Hex(request.Token.Trim());
        var match = await repository.FindVerificationTokenWithUserAsync(tokenHash, cancellationToken);
        var nowUtc = clock.UtcNow;

        if (match is null ||
            match.Value.Token.Purpose != SecurityTokenPurpose.VerifyEmail ||
            match.Value.Token.IsConsumed ||
            match.Value.Token.IsExpired(nowUtc))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Token,
                "Verification link is invalid or has expired.",
                IdentityErrorCodes.TokenInvalidOrExpired);
        }

        var (token, user) = match.Value;
        var confirmOutcome = user.ConfirmEmail(nowUtc);
        if (confirmOutcome is DomainFailure failure)
        {
            return failure;
        }

        token.Consume(nowUtc);
        await repository.SaveVerificationAsync(cancellationToken);

        return new VerifyEmailResponse(VerifiedStatus, "Email has been verified.");
    }
}

public sealed class ResendVerificationHandler(
    IVerificationRepository repository,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public const string NeutralResendMessage =
        "If an unverified account exists for this email, a new activation link has been queued.";

    public async Task<Outcome<RegisterAcceptedResponse>> HandleAsync(
        ResendVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (Email.Create(request.Email) is DomainFailure failure)
        {
            return failure;
        }

        var email = Email.FromTrusted(request.Email.Trim().ToLowerInvariant());
        var user = await repository.FindPendingUserByNormalizedEmailAsync(email.Normalized, cancellationToken);

        if (user is not null && user.Status == UserStatus.Pending)
        {
            var nowUtc = clock.UtcNow;
            var rawToken = cryptoTokenService.GenerateOpaqueToken();
            var tokenHash = cryptoTokenService.ComputeSha256Hex(rawToken);
            var expiresAtUtc = nowUtc.AddHours(IdentityApplicationConstants.VerificationTokenExpiryHours);

            var newToken = SecurityToken.Create(user.Id, SecurityTokenPurpose.VerifyEmail, tokenHash, expiresAtUtc);
            var payload = JsonSerializer.Serialize(new ActivationEmailOutboxPayload(
                user.Id,
                user.Email,
                user.Profile?.DisplayName ?? user.Email,
                user.Profile?.UiLocale ?? DefaultLocales.Ukrainian,
                rawToken,
                expiresAtUtc));

            await repository.ReplaceVerificationTokenWithOutboxAsync(
                user.Id,
                newToken,
                OutboxMessageTypes.ActivationEmail,
                payload,
                $"activation-resend:{user.Id}:{newToken.Id}",
                nowUtc,
                cancellationToken);
        }

        return new RegisterAcceptedResponse(RegisterUserHandler.AcceptedStatus, NeutralResendMessage);
    }
}
