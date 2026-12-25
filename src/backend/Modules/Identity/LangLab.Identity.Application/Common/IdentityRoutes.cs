namespace LangLab.Identity.Application.Common;

public static class IdentityRoutes
{
    public const string RegisterRoute = "/api/auth/register";
    public const string VerifyEmailRoute = "/api/auth/verify-email";
    public const string ResendVerificationRoute = "/api/auth/resend-verification";
    public const string LoginRoute = "/api/auth/login";
    public const string RefreshRoute = "/api/auth/refresh";
    public const string LogoutRoute = "/api/auth/logout";
    public const string ForgotPasswordRoute = "/api/auth/forgot-password";
    public const string ResetPasswordRoute = "/api/auth/reset-password";
    public const string MeRoute = "/api/me";
    public const string MeEntitlementsRoute = "/api/me/entitlements";

    public const string MySessionsRoute = "/api/me/sessions";
    public const string MySessionByIdRoute = "/api/me/sessions/{id:guid}";
    public const string RevokeAllMySessionsRoute = "/api/me/sessions/revoke-all";

    public const string MeProfileRoute = "/api/me/profile";
    public const string MeLocaleRoute = "/api/me/locale";

    public const string DataRequestsRoute = "/api/me/data-requests";
    public const string DataRequestByIdRoute = "/api/me/data-requests/{id:guid}";
    public const string DataRequestDownloadRoute = "/api/me/data-requests/{id:guid}/download";

    public const string MfaStatusRoute = "/api/me/security/mfa";
    public const string MfaEnrollRoute = "/api/me/security/mfa/enroll";
    public const string MfaConfirmRoute = "/api/me/security/mfa/confirm";
    public const string MfaDisableRoute = "/api/me/security/mfa/disable";
    public const string MfaVerifyLoginRoute = "/api/auth/mfa/verify";
    public const string ExternalLoginsRoute = "/api/me/security/external-logins";
    public const string ExternalLoginByIdRoute = "/api/me/security/external-logins/{id:guid}";
    public const string OidcProvidersRoute = "/api/auth/oidc/providers";
    public const string GoogleAuthorizeRoute = "/api/auth/oidc/google/authorize";
    public const string GoogleCallbackRoute = "/api/auth/oidc/google/callback";
    public const string OidcStartRoute = "/api/auth/oidc/{provider}/start";
    public const string OidcCallbackRoute = "/api/auth/oidc/{provider}/callback";

    public const string AdminUsersRoute = "/api/admin/users";
    public const string AdminUserByIdRoute = "/api/admin/users/{id:guid}";
    public const string AdminUserRevokeSessionsRoute = "/api/admin/users/{id:guid}/revoke-sessions";
    public const string AdminUserRolesRoute = "/api/admin/users/{id:guid}/roles";
    public const string AdminUserRoleAssignmentRoute = "/api/admin/users/{id:guid}/roles/{assignmentId:guid}";
    public const string AdminRolesRoute = "/api/admin/roles";
    public const string AdminAuditLogsRoute = "/api/admin/audit-logs";

    public const string JobsRoute = "/api/admin/system/jobs";
    public const string RetryJobRoute = "/api/admin/system/jobs/{id:guid}/retry";
    public const string SettingsRoute = "/api/admin/system/settings";
    public const string SettingByKeyRoute = "/api/admin/system/settings/{key}";
    public const string FeatureFlagsRoute = "/api/admin/system/feature-flags";
    public const string FeatureFlagByKeyRoute = "/api/admin/system/feature-flags/{key}";
    public const string AuditRoute = "/api/admin/system/audit";
}
