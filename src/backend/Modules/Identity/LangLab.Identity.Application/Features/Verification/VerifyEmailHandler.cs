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
