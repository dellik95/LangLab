using LangLab.Identity.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.Identity.Application.PasswordRecovery;
using LangLab.Identity.Application.Register;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Application.Verification;

namespace LangLab.Api.Endpoints;

public static class AuthEndpoints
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
    private const string AuthCookiePath = "/api/auth";

    public static void AppendRefreshCookie(HttpContext httpContext, string rawToken, DateTimeOffset expiresAtUtc)
    {
        httpContext.Response.Cookies.Append(
            IdentitySessionProtocol.RefreshCookieName,
            rawToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = AuthCookiePath,
                Expires = expiresAtUtc
            });
    }

    public static void ClearRefreshCookie(HttpContext httpContext)
    {
        httpContext.Response.Cookies.Delete(
            IdentitySessionProtocol.RefreshCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Path = AuthCookiePath
            });
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(RegisterRoute, async (
            RegisterUserRequest request,
            RegisterUserHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
            var outcome = await handler.HandleAsync(request, clientIp, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("RegisterUser")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(VerifyEmailRoute, async (
            VerifyEmailRequest request,
            VerifyEmailHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithName("VerifyEmail")
        .WithTags(ApiTags.Auth)
        .Produces<VerifyEmailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(ResendVerificationRoute, async (
            ResendVerificationRequest request,
            ResendVerificationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ResendVerification")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(LoginRoute, async (
            LoginRequest request,
            LoginHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var deviceInfo = httpContext.Request.Headers.UserAgent.ToString();
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var outcome = await handler.HandleAsync(request, deviceInfo, ct, rawIp);
            return outcome.ToHttpResult(httpContext, pair =>
            {
                if (pair.MfaRequired)
                {
                    return Results.Ok(new AuthSessionResponse(string.Empty, pair.AccessTokenExpiresAtUtc, pair.User, MfaRequired: true, MfaChallengeToken: pair.MfaChallengeToken));
                }

                AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
                return Results.Ok(new AuthSessionResponse(pair.AccessToken, pair.AccessTokenExpiresAtUtc, pair.User));
            });
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("Login")
        .WithTags(ApiTags.Auth)
        .Produces<AuthSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(RefreshRoute, async (
            RefreshSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var rawToken = httpContext.Request.Cookies[IdentitySessionProtocol.RefreshCookieName];
            var deviceInfo = httpContext.Request.Headers.UserAgent.ToString();
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var outcome = await handler.HandleAsync(rawToken, deviceInfo, ct, rawIp);
            return outcome.ToHttpResult(httpContext, pair =>
            {
                if (pair.MfaRequired)
                {
                    return Results.Ok(new AuthSessionResponse(string.Empty, pair.AccessTokenExpiresAtUtc, pair.User, MfaRequired: true, MfaChallengeToken: pair.MfaChallengeToken));
                }

                AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
                return Results.Ok(new AuthSessionResponse(pair.AccessToken, pair.AccessTokenExpiresAtUtc, pair.User));
            });
        })
        .AddEndpointFilter<OriginCsrfEndpointFilter>()
        .WithName("RefreshSession")
        .WithTags(ApiTags.Auth)
        .Produces<AuthSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(LogoutRoute, async (
            LogoutHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var rawToken = httpContext.Request.Cookies[IdentitySessionProtocol.RefreshCookieName];
            await handler.HandleAsync(rawToken, ct);
            ClearRefreshCookie(httpContext);
            return Results.NoContent();
        })
        .AddEndpointFilter<OriginCsrfEndpointFilter>()
        .WithName("Logout")
        .WithTags(ApiTags.Auth)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(ForgotPasswordRoute, async (
            ForgotPasswordRequest request,
            ForgotPasswordHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ForgotPassword")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(ResetPasswordRoute, async (
            ResetPasswordRequest request,
            ResetPasswordHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(request, traceId, ct);
            return outcome.ToHttpResult(httpContext, response =>
            {
                ClearRefreshCookie(httpContext);
                return Results.Ok(response);
            });
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ResetPassword")
        .WithTags(ApiTags.Auth)
        .Produces<ResetPasswordResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapGet(MeRoute, async (
            ICurrentUser currentUser,
            GetCurrentUserHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("GetCurrentUser")
        .WithTags(ApiTags.Auth)
        .Produces<AuthenticatedUserDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapGet(MeEntitlementsRoute, async (
            ICurrentUser currentUser,
            IEntitlementChecker entitlementChecker,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var snapshot = await entitlementChecker.GetUserEntitlementsAsync(userId, ct);
            return Results.Ok(snapshot);
        })
        .RequireAuthorization()
        .WithName("GetMyEntitlements")
        .WithTags(ApiTags.Auth)
        .Produces<UserEntitlementSnapshot>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }
}
