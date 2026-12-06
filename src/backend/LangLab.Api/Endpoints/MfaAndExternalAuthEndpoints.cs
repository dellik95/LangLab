using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Security;
using LangLab.Identity.Application.Sessions;

namespace LangLab.Api.Endpoints;

public static class MfaAndExternalAuthEndpoints
{
    public const string MfaStatusRoute = "/api/me/security/mfa";
    public const string MfaEnrollRoute = "/api/me/security/mfa/enroll";
    public const string MfaConfirmRoute = "/api/me/security/mfa/confirm";
    public const string MfaDisableRoute = "/api/me/security/mfa/disable";
    public const string MfaVerifyLoginRoute = "/api/auth/mfa/verify";
    public const string ExternalLoginsRoute = "/api/me/security/external-logins";
    public const string ExternalLoginByIdRoute = "/api/me/security/external-logins/{id:guid}";
    public const string OidcStartRoute = "/api/auth/oidc/{provider}/start";
    public const string OidcCallbackRoute = "/api/auth/oidc/{provider}/callback";

    public static IEndpointRouteBuilder MapMfaAndExternalAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(MfaStatusRoute, async (
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.GetMfaStatusAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(MfaEnrollRoute, async (
            BeginMfaEnrollRequest request,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.BeginMfaEnrollmentAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(MfaConfirmRoute, async (
            ConfirmMfaEnrollRequest request,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.ConfirmMfaEnrollmentAsync(userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(MfaDisableRoute, async (
            DisableMfaRequest request,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.DisableMfaAsync(userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(MfaVerifyLoginRoute, async (
            VerifyMfaLoginRequest request,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var deviceInfo = httpContext.Request.Headers.UserAgent.ToString();
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var outcome = await handler.VerifyMfaLoginAsync(request, deviceInfo, rawIp, ct);
            return outcome.ToHttpResult(httpContext, pair =>
            {
                AuthEndpoints.AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
                return Results.Ok(new AuthSessionResponse(pair.AccessToken, pair.AccessTokenExpiresAtUtc, pair.User));
            });
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithTags(ApiTags.Auth);

        app.MapGet(ExternalLoginsRoute, async (
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.ListExternalLoginsAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(OidcStartRoute, async (
            string provider,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.StartExternalOidcAsync(provider, currentUser.UserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithTags(ApiTags.Auth);

        app.MapPost(OidcCallbackRoute, async (
            string provider,
            OidcCallbackRequest request,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.CompleteExternalLinkCallbackAsync(provider, userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ExternalLoginsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapDelete(ExternalLoginByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            MfaAndExternalLoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.UnlinkExternalLoginAsync(userId, id, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        return app;
    }
}
