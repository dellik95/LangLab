using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Teams;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Endpoints;

public static class TeamEndpoints
{
    public const string TeamsRoute = "/api/teams";
    public const string TeamInvitesRoute = "/api/teams/{id:guid}/invites";
    public const string AcceptInviteRoute = "/api/team-invites/accept";
    public const string RemoveMemberRoute = "/api/teams/{id:guid}/members/{userId:guid}";
    public const string AssignCourseRoute = "/api/teams/{id:guid}/assignments";
    public const string TeamProgressRoute = "/api/teams/{id:guid}/progress";

    public static IEndpointRouteBuilder MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(TeamsRoute, async (
            ICurrentUser currentUser,
            TeamsHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.ListMyTeamsAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Teams);

        app.MapPost(TeamsRoute, async (
            CreateTeamRequest request,
            ICurrentUser currentUser,
            IdentityDbContext identityDb,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var user = await identityDb.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email })
                .SingleOrDefaultAsync(ct);
            var displayName = await identityDb.UserProfiles.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => p.DisplayName)
                .SingleOrDefaultAsync(ct);

            var outcome = await handler.CreateTeamAsync(
                userId,
                displayName ?? user?.Email ?? "Owner",
                user?.Email ?? "owner@langlab.local",
                request,
                ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TeamsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapPost(TeamInvitesRoute, async (
            Guid id,
            CreateTeamInviteRequest request,
            ICurrentUser currentUser,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.CreateInviteAsync(id, userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TeamsRoute}/{id}/invites/{dto.InvitationId}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapPost(AcceptInviteRoute, async (
            AcceptTeamInviteRequest request,
            ICurrentUser currentUser,
            IdentityDbContext identityDb,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var user = await identityDb.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email })
                .SingleOrDefaultAsync(ct);
            var displayName = await identityDb.UserProfiles.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => p.DisplayName)
                .SingleOrDefaultAsync(ct);

            var outcome = await handler.AcceptInviteAsync(
                userId,
                displayName ?? user?.Email ?? "Member",
                user?.Email ?? "member@langlab.local",
                request,
                ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Teams);

        app.MapDelete(RemoveMemberRoute, async (
            Guid id,
            Guid userId,
            ICurrentUser currentUser,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.RemoveMemberAsync(id, actorId, userId, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapPost(AssignCourseRoute, async (
            Guid id,
            AssignTeamCourseRequest request,
            ICurrentUser currentUser,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.AssignCourseAsync(id, actorId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TeamsRoute}/{id}/assignments/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapGet(TeamProgressRoute, async (
            Guid id,
            ICurrentUser currentUser,
            TeamsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.GetTeamProgressAsync(id, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Teams);

        return app;
    }
}
