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
