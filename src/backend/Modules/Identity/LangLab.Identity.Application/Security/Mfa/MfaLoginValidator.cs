namespace LangLab.Identity.Application.Security.Mfa;

internal static class MfaLoginValidator
{
    internal static bool HasChallengeAndCode(VerifyMfaLoginRequest request) =>
        !string.IsNullOrWhiteSpace(request.ChallengeToken) && !string.IsNullOrWhiteSpace(request.Code);
}
