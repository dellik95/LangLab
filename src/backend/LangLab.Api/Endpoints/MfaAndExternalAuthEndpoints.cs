using LangLab.Identity.Application.Security.ExternalLogins;
using LangLab.Identity.Application.Security.Mfa;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Security;
using LangLab.Identity.Application.Sessions;

namespace LangLab.Api.Endpoints;

public static partial class MfaAndExternalAuthEndpoints
{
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
    private const string ReturnUrlCookieName = "langlab_oidc_return";

    public static IEndpointRouteBuilder MapMfaAndExternalAuthEndpoints(this IEndpointRouteBuilder app)
    {
        MapMfa(app);
        MapExternalLogin(app);
        return app;
    }
}
