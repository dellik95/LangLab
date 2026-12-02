namespace LangLab.Identity.Contracts;

public static class AuthorizationPolicies
{
    public const string AuthenticatedUser = "AuthenticatedUser";
    public const string StudentOrAdmin = "StudentOrAdmin";
    public const string AdminOnly = "AdminOnly";
}
