using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.PasswordRecovery;

public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Token, string NewPassword);
public sealed record ResetPasswordResponse(string Status, string Message);

public sealed record PasswordResetOutboxPayload(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string RawToken,
    DateTimeOffset ExpiresAtUtc);

public interface IPasswordRecoveryRepository
{
    Task<User?> FindActiveUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<(SecurityToken Token, User User)?> FindResetTokenWithUserAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task ReplaceResetTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
    Task CompletePasswordResetAndRevokeSessionsAsync(
        User user,
        SecurityToken consumedToken,
        DateTimeOffset nowUtc,
        string traceId,
        CancellationToken cancellationToken = default);
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("Reset token is required.");
        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(ValidationLimits.PasswordMinLength)
                .WithMessage($"Password must be at least {ValidationLimits.PasswordMinLength} characters long.")
            .MaximumLength(ValidationLimits.PasswordMaxLength)
            .Matches("[A-Za-z]").WithMessage("Password must contain at least one letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
    }
}

public sealed class ForgotPasswordHandler(
    IPasswordRecoveryRepository repository,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public const string NeutralMessage =
        "If an active account exists for that email, password reset instructions have been sent.";

    public async Task<Outcome<RegisterAcceptedResponse>> HandleAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        if (Email.Create(request.Email) is DomainFailure failure)
        {
            return failure;
        }

        var email = Email.FromTrusted(request.Email.Trim().ToLowerInvariant());
        var user = await repository.FindActiveUserByNormalizedEmailAsync(email.Normalized, cancellationToken);

        if (user is not null && user.Status == UserStatus.Active)
        {
            var nowUtc = clock.UtcNow;
            var rawToken = cryptoTokenService.GenerateOpaqueToken();
            var tokenHash = cryptoTokenService.ComputeSha256Hex(rawToken);
            var expiresAtUtc = nowUtc.AddHours(IdentityApplicationConstants.PasswordResetTokenExpiryHours);

            var token = SecurityToken.Create(user.Id, SecurityTokenPurpose.ResetPassword, tokenHash, expiresAtUtc);
            var payload = JsonSerializer.Serialize(new PasswordResetOutboxPayload(
                user.Id,
                user.Email,
                user.Profile?.DisplayName ?? user.Email,
                user.Profile?.UiLocale ?? DefaultLocales.Ukrainian,
                rawToken,
                expiresAtUtc));

            await repository.ReplaceResetTokenWithOutboxAsync(
                user.Id,
                token,
                OutboxMessageTypes.PasswordResetEmail,
                payload,
                $"password-reset:{user.Id}:{token.Id}",
                nowUtc,
                cancellationToken);
        }

        return new RegisterAcceptedResponse(RegisterUserHandler.AcceptedStatus, NeutralMessage);
    }
}

public sealed class ResetPasswordHandler(
    IValidator<ResetPasswordRequest> validator,
    IPasswordRecoveryRepository repository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public const string ResetStatus = "Reset";

    public async Task<Outcome<ResetPasswordResponse>> HandleAsync(
        ResetPasswordRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var validationFailure = await validator.ValidateToFailureAsync(request, cancellationToken);
        if (validationFailure is not null)
        {
            return (DomainFailure)validationFailure;
        }

        var nowUtc = clock.UtcNow;
        var tokenHash = cryptoTokenService.ComputeSha256Hex(request.Token.Trim());
        var match = await repository.FindResetTokenWithUserAsync(tokenHash, cancellationToken);

        if (match is null ||
            match.Value.Token.Purpose != SecurityTokenPurpose.ResetPassword ||
            match.Value.Token.IsConsumed ||
            match.Value.Token.IsExpired(nowUtc) ||
            match.Value.User.Status != UserStatus.Active)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Token,
                "Password reset link is invalid or has expired.",
                IdentityErrorCodes.TokenInvalidOrExpired);
        }

        var (token, user) = match.Value;
        user.ChangePassword(passwordHasher.HashPassword(request.NewPassword));
        token.Consume(nowUtc);

        await repository.CompletePasswordResetAndRevokeSessionsAsync(user, token, nowUtc, traceId, cancellationToken);

        return new ResetPasswordResponse(ResetStatus, "Password has been reset and all active sessions revoked.");
    }
}
