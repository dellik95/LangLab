namespace LangLab.Identity.Application.Features.Security.Mfa;

public interface IMfaChallengeIssuer
{
    Task<string?> TryCreateChallengeIfMfaEnabledAsync(Guid userId, bool rememberMe, CancellationToken ct);
}
