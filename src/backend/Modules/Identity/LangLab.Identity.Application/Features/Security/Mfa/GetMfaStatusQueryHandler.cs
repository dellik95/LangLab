
namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class GetMfaStatusQueryHandler(IMfaRepository repository)
{
    public async Task<MfaStatusDto> HandleAsync(Guid userId, CancellationToken ct = default)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null || !cred.IsEnabled)
        {
            return new MfaStatusDto(false, null, 0);
        }

        var codes = await repository.ListRecoveryCodesAsync(userId, ct);
        return new MfaStatusDto(true, cred.EnabledAtUtc, codes.Count(c => c.IsUnused));
    }
}
