namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public sealed record ExternalLoginDto(
    Guid Id,
    string Provider,
    string Email,
    DateTimeOffset LinkedAtUtc);

public sealed record OidcStartResponse(
    string Provider,
    string State,
    string Nonce,
    string AuthorizationUrl,
    DateTimeOffset ExpiresAtUtc);

public sealed record OidcCallbackRequest(
    string State,
    string Nonce,
    string Subject,
    string Email);
