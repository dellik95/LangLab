using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Community.Application.Features.Teams;
using LangLab.Identity.Contracts;

namespace LangLab.Community.Application.Features.Teams;

public sealed class TeamEndpoints : IEndpoint
{
    public const string TeamsRoute = "/api/teams";
    public const string TeamInvitesRoute = "/api/teams/{id:guid}/invites";
    public const string AcceptInviteRoute = "/api/team-invites/accept";
    public const string RemoveMemberRoute = "/api/teams/{id:guid}/members/{userId:guid}";
    public const string AssignCourseRoute = "/api/teams/{id:guid}/assignments";
    public const string TeamProgressRoute = "/api/teams/{id:guid}/progress";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapTeamEndpoints(app);

    private static IEndpointRouteBuilder MapTeamEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(TeamsRoute, async (
            ICurrentUser currentUser,
            ListMyTeamsQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            return Results.Ok(await handler.HandleAsync(userId, ct));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Teams);

        app.MapPost(TeamsRoute, async (
            CreateTeamRequest request,
            ICurrentUser currentUser,
            ICommunityProfileReader profiles,
            CreateTeamCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var profile = await profiles.FindAsync(userId, ct);

            var outcome = await handler.HandleAsync(
                userId,
                profile?.DisplayName ?? profile?.Email ?? "Owner",
                profile?.Email ?? "owner@langlab.local",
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
            CreateInviteCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TeamsRoute}/{id}/invites/{dto.InvitationId}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapPost(AcceptInviteRoute, async (
            AcceptTeamInviteRequest request,
            ICurrentUser currentUser,
            ICommunityProfileReader profiles,
            AcceptInviteCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var profile = await profiles.FindAsync(userId, ct);

            var outcome = await handler.HandleAsync(
                userId,
                profile?.DisplayName ?? profile?.Email ?? "Member",
                profile?.Email ?? "member@langlab.local",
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
            RemoveMemberCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, actorId, userId, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapPost(AssignCourseRoute, async (
            Guid id,
            AssignTeamCourseRequest request,
            ICurrentUser currentUser,
            AssignCourseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, actorId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TeamsRoute}/{id}/assignments/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Teams);

        app.MapGet(TeamProgressRoute, async (
            Guid id,
            ICurrentUser currentUser,
            GetTeamProgressQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .Produces<TeamProgressDto>()
        .WithTags(ApiTags.Teams);

        return app;
    }
}

