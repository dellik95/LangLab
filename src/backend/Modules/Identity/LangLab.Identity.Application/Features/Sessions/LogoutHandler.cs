using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed class LogoutHandler(
    ISessionRepository repository,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public async Task HandleAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        var tokenHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken.Trim());
        var existing = await repository.FindRefreshSessionByTokenHashAsync(tokenHash, cancellationToken);
        if (existing is null || existing.IsRevoked)
        {
            return;
        }

        existing.Revoke(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
