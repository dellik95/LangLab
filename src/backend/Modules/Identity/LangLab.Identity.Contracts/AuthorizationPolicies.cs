namespace LangLab.Identity.Contracts;

public static class AuthorizationPolicies
{
    public const string AuthenticatedUser = "AuthenticatedUser";
    public const string StudentOrAdmin = "StudentOrAdmin";
    public const string AdminOnly = "AdminOnly";
    public const string AdminConsoleAccess = "AdminConsoleAccess";
    public const string ContentEdit = "ContentEdit";
    public const string ContentReview = "ContentReview";
    public const string ContentPublish = "ContentPublish";
    public const string SupportRead = "SupportRead";
}
