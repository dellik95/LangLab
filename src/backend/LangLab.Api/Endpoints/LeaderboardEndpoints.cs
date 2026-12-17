using LangLab.Api.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Leaderboards;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class LeaderboardEndpoints
{
    public const string PreferenceRoute = "/api/me/leaderboard-preference";
    public const string LeaderboardsRoute = "/api/leaderboards";
    public const string TeamChallengesRoute = "/api/teams/{id:guid}/challenges";

    public static IEndpointRouteBuilder MapLeaderboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(PreferenceRoute, async (
            string? targetLanguage,
            ICurrentUser currentUser,
            ICommunityProfileReader profiles,
            GetLeaderboardPreferenceQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var displayName = (await profiles.FindAsync(userId, ct))?.DisplayName ?? "Learner";
            var pref = await handler.HandleAsync(userId, targetLanguage ?? "es", displayName, ct);
            return Results.Ok(pref);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapPut(PreferenceRoute, async (
            UpdateLeaderboardPreferenceRequest request,
            ICurrentUser currentUser,
            UpdatePreferenceCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapGet(LeaderboardsRoute, async (
            string? period,
            string? scope,
            string? targetLanguage,
            Guid? teamId,
            ICurrentUser currentUser,
            GetLeaderboardQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(
                userId,
                period ?? "weekly",
                scope ?? "global",
                targetLanguage ?? "es",
                teamId,
                ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapGet(TeamChallengesRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ListTeamChallengesQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapPost(TeamChallengesRoute, async (
            Guid id,
            CreateGroupChallengeRequest request,
            ICurrentUser currentUser,
            CreateTeamChallengeCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/teams/{id}/challenges/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.TeamManage)
        .WithTags(ApiTags.Community);

        return app;
    }
}
