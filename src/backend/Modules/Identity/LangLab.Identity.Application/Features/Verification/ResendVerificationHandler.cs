using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Verification;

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
                $"{OutboxMessageTypes.ResendPrefix(user.Id)}{newToken.Id}",
                nowUtc,
                cancellationToken);
        }

        return new RegisterAcceptedResponse(RegisterUserHandler.AcceptedStatus, NeutralResendMessage);
    }
}
