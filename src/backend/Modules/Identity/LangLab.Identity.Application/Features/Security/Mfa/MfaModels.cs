namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed record MfaStatusDto(
    bool IsEnabled,
    DateTimeOffset? EnabledAtUtc,
    int RemainingRecoveryCodes);

public sealed record BeginMfaEnrollRequest(string CurrentPassword);

public sealed record MfaEnrollSetupDto(
    string SecretBase32,
    string OtpAuthUri,
    string Issuer,
    string AccountEmail);

public sealed record ConfirmMfaEnrollRequest(string Code);

public sealed record MfaEnabledResultDto(
    bool IsEnabled,
    IReadOnlyList<string> RecoveryCodes);

public sealed record DisableMfaRequest(string CurrentPassword);

public sealed record VerifyMfaLoginRequest(
    string ChallengeToken,
    string Code);
