namespace LangLab.Identity.Application.Features.Security;

public sealed record VerifiedExternalIdentity(
    string Issuer,
    string Subject,
    string Email,
    string DisplayName,
    bool EmailVerified);
public sealed record OidcProviderAvailabilityDto(
    string Provider,
    bool EnabledByFlag,
    bool Configured,
    bool Ready);
public sealed record OidcProvidersResponseDto(
    OidcProviderAvailabilityDto Google,
    OidcProviderAvailabilityDto Microsoft,
    OidcProviderAvailabilityDto Apple);
