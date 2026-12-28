using LangLab.Identity.Application.Features.SystemOps;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed class GetProvidersStatusQueryHandler(IExternalLoginRepository repository)
{
    public async Task<OidcProvidersResponseDto> HandleAsync(bool googleConfigured, CancellationToken ct = default)
    {
        var googleFlag = await repository.IsFeatureFlagEnabledAsync(SystemDefaults.GoogleEnabled, ct);
        var msFlag = await repository.IsFeatureFlagEnabledAsync(SystemDefaults.MicrosoftEnabled, ct);
        var appleFlag = await repository.IsFeatureFlagEnabledAsync(SystemDefaults.AppleEnabled, ct);

        return new OidcProvidersResponseDto(
            new OidcProviderAvailabilityDto(SystemDefaults.Google, googleFlag, googleConfigured, googleFlag && googleConfigured),
            new OidcProviderAvailabilityDto(SystemDefaults.Microsoft, msFlag, false, false),
            new OidcProviderAvailabilityDto(SystemDefaults.Apple, appleFlag, false, false));
    }
}
