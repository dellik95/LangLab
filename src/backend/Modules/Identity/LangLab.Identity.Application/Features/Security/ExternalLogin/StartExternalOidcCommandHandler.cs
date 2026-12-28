using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class StartExternalOidcCommandHandler(
    IExternalLoginRepository repository,
    IClock clock)
{
    public async Task<Outcome<OidcStartResponse>> HandleAsync(
        string provider,
        Guid? initiatingUserId,
        CancellationToken ct = default)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        if (!ExternalLoginValidator.SupportsProvider(normalized))
        {
            return (DomainFailure)ValidationFailure.ForField("provider", $"Unsupported OIDC provider '{provider}'.");
        }

        if (normalized == "apple" && !await repository.IsFeatureFlagEnabledAsync("oidc.apple.enabled", ct))
        {
            return (DomainFailure)new ForbiddenFailure("PROVIDER_DISABLED", "Sign in with Apple is disabled by feature flag.");
        }

        var now = clock.UtcNow;
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var entity = OidcAuthState.Create(state, nonce, normalized, initiatingUserId.HasValue ? "link" : "login", initiatingUserId, now, TimeSpan.FromMinutes(10));
        await repository.AddOidcStateAsync(entity, ct);
        await repository.SaveChangesAsync(ct);

        var authUrl = $"/auth/oidc/{normalized}/callback?state={state}&nonce={nonce}";
        return new OidcStartResponse(normalized, state, nonce, authUrl, entity.ExpiresAtUtc);
    }
}
