
namespace LangLab.Identity.Application.Security.ExternalLogins;

public sealed class GetProvidersStatusQueryHandler(IExternalLoginRepository repository)
{
    public async Task<OidcProvidersResponseDto> HandleAsync(bool googleConfigured, CancellationToken ct = default)
    {
        var googleFlag = await repository.IsFeatureFlagEnabledAsync("oidc.google.enabled", ct);
        var msFlag = await repository.IsFeatureFlagEnabledAsync("oidc.microsoft.enabled", ct);
        var appleFlag = await repository.IsFeatureFlagEnabledAsync("oidc.apple.enabled", ct);

        return new OidcProvidersResponseDto(
            new OidcProviderAvailabilityDto("google", googleFlag, googleConfigured, googleFlag && googleConfigured),
            new OidcProviderAvailabilityDto("microsoft", msFlag, false, false),
            new OidcProviderAvailabilityDto("apple", appleFlag, false, false));
    }
}
