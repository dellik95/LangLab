using System.Security.Claims;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public sealed record RevokeAllSessionsRequest(bool RevokeCurrentToo = false);

public static class SessionEndpoints
{
    public const string MySessionsRoute = "/api/me/sessions";
    public const string MySessionByIdRoute = "/api/me/sessions/{id:guid}";
    public const string RevokeAllMySessionsRoute = "/api/me/sessions/revoke-all";

    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(MySessionsRoute, async (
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

        app.MapDelete(MySessionByIdRoute, async (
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

        app.MapPost(RevokeAllMySessionsRoute, async (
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
                AuthEndpoints.ClearRefreshCookie(httpContext);
            }

            return Results.Ok(res);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RevokeAllMySessions")
        .WithTags(ApiTags.Auth)
        .Produces<RevokeAllSessionsResponse>(StatusCodes.Status200OK);

        return app;
    }

    private static Guid? ExtractSessionFamilyId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(IdentitySessionProtocol.SessionFamilyClaim);
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}
