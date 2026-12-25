using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.PasswordRecovery;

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
                $"{OutboxMessageTypes.PasswordResetPrefix(user.Id)}{token.Id}",
                nowUtc,
                cancellationToken);
        }

        return new RegisterAcceptedResponse(RegisterUserHandler.AcceptedStatus, NeutralMessage);
    }
}
