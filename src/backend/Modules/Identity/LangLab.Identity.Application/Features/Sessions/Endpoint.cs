using System.Security.Claims;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application.Features.Sessions;

public sealed record RevokeAllSessionsRequest(bool RevokeCurrentToo = false);

public sealed class SessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(IdentityRoutes.LoginRoute, async (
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

                AuthCookies.AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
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

        app.MapPost(IdentityRoutes.RefreshRoute, async (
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

                AuthCookies.AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
                return Results.Ok(new AuthSessionResponse(pair.AccessToken, pair.AccessTokenExpiresAtUtc, pair.User));
            });
        })
        .AddEndpointFilter<OriginCsrfEndpointFilter>()
        .WithName("RefreshSession")
        .WithTags(ApiTags.Auth)
        .Produces<AuthSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(IdentityRoutes.LogoutRoute, async (
            LogoutHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var rawToken = httpContext.Request.Cookies[IdentitySessionProtocol.RefreshCookieName];
            await handler.HandleAsync(rawToken, ct);
            AuthCookies.ClearRefreshCookie(httpContext);
            return Results.NoContent();
        })
        .AddEndpointFilter<OriginCsrfEndpointFilter>()
        .WithName("Logout")
        .WithTags(ApiTags.Auth)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapGet(IdentityRoutes.MeRoute, async (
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

        app.MapGet(IdentityRoutes.MeEntitlementsRoute, async (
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

        app.MapGet(IdentityRoutes.MySessionsRoute, async (
            ICurrentUser currentUser,
            HttpContext httpContext,
            ListMySessionsQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var familyId = ExtractSessionFamilyId(httpContext.User);
            var sessions = await handler.HandleAsync(userId, familyId, ct);
            return Results.Ok(sessions);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("ListMyActiveSessions")
        .WithTags(ApiTags.Auth)
        .Produces<IReadOnlyList<UserSessionDto>>(StatusCodes.Status200OK);

        app.MapDelete(IdentityRoutes.MySessionByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            RevokeSessionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RevokeMySession")
        .WithTags(ApiTags.Auth)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(IdentityRoutes.RevokeAllMySessionsRoute, async (
            RevokeAllSessionsRequest? request,
            ICurrentUser currentUser,
            HttpContext httpContext,
            RevokeAllSessionsCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var familyId = ExtractSessionFamilyId(httpContext.User);
            var revokeCurrent = request?.RevokeCurrentToo ?? false;
            var res = await handler.HandleAsync(userId, familyId, revokeCurrent, ct);
            if (revokeCurrent)
            {
                AuthCookies.ClearRefreshCookie(httpContext);
            }

            return Results.Ok(res);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RevokeAllMySessions")
        .WithTags(ApiTags.Auth)
        .Produces<RevokeAllSessionsResponse>(StatusCodes.Status200OK);
    }

    private static Guid? ExtractSessionFamilyId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(IdentitySessionProtocol.SessionFamilyClaim);
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}
