using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class ConfirmMfaEnrollmentCommandHandler(
    IMfaRepository repository,
    IClock clock)
{
    public async Task<Outcome<MfaEnabledResultDto>> HandleAsync(
        Guid userId,
        ConfirmMfaEnrollRequest request,
        string traceId,
        CancellationToken ct = default)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null)
        {
            return (DomainFailure)new NotFoundFailure("MfaCredential", userId.ToString());
        }

        var now = clock.UtcNow;
        if (!TotpHelper.VerifyCode(cred.SecretBase32, request.Code, now))
        {
            return (DomainFailure)ValidationFailure.ForField("code", "Invalid 6-digit authenticator code.");
        }

        cred.Activate(now);

        var plainCodes = new List<string>(10);
        var hashedEntities = new List<MfaRecoveryCode>(10);
        for (var i = 0; i < 10; i++)
        {
            var part1 = Convert.ToHexString(RandomNumberGenerator.GetBytes(2)).ToUpperInvariant();
            var part2 = Convert.ToHexString(RandomNumberGenerator.GetBytes(2)).ToUpperInvariant();
            var plain = $"{part1}-{part2}";
            plainCodes.Add(plain);
            hashedEntities.Add(MfaRecoveryCode.Create(userId, LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(plain)));
        }

        await repository.ReplaceRecoveryCodesAsync(userId, hashedEntities, ct);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(userId, userId, AuditAction.MfaEnabled, null, "{\"mfaEnabled\":true}", traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new MfaEnabledResultDto(true, plainCodes);
    }
}
