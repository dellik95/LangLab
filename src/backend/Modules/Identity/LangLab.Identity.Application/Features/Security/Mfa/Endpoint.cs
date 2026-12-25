using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Application.Features.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class MfaEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(IdentityRoutes.MfaStatusRoute, async (
            ICurrentUser currentUser,
            GetMfaStatusQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.HandleAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.MfaEnrollRoute, async (
            BeginMfaEnrollRequest request,
            ICurrentUser currentUser,
            BeginMfaEnrollmentCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.MfaConfirmRoute, async (
            ConfirmMfaEnrollRequest request,
            ICurrentUser currentUser,
            ConfirmMfaEnrollmentCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.MfaDisableRoute, async (
            DisableMfaRequest request,
            ICurrentUser currentUser,
            DisableMfaCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Auth);

        app.MapPost(IdentityRoutes.MfaVerifyLoginRoute, async (
            VerifyMfaLoginRequest request,
            VerifyMfaLoginCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var deviceInfo = httpContext.Request.Headers.UserAgent.ToString();
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var outcome = await handler.HandleAsync(request, deviceInfo, rawIp, ct);
            return outcome.ToHttpResult(httpContext, pair =>
            {
                AuthCookies.AppendRefreshCookie(httpContext, pair.RawRefreshToken, pair.RefreshTokenExpiresAtUtc);
                return Results.Ok(new AuthSessionResponse(pair.AccessToken, pair.AccessTokenExpiresAtUtc, pair.User));
            });
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithTags(ApiTags.Auth);
    }
}
