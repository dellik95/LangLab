using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Leaderboards;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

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
            IdentityDbContext identityDb,
            LeaderboardsHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var displayName = await identityDb.UserProfiles.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => p.DisplayName)
                .SingleOrDefaultAsync(ct) ?? "Learner";
            var pref = await handler.GetPreferenceAsync(userId, targetLanguage ?? "es", displayName, ct);
            return Results.Ok(pref);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapPut(PreferenceRoute, async (
            UpdateLeaderboardPreferenceRequest request,
            ICurrentUser currentUser,
            LeaderboardsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.UpdatePreferenceAsync(userId, request, ct);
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
            LeaderboardsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.GetLeaderboardAsync(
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
            LeaderboardsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.ListTeamChallengesAsync(id, userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        app.MapPost(TeamChallengesRoute, async (
            Guid id,
            CreateGroupChallengeRequest request,
            ICurrentUser currentUser,
            LeaderboardsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.CreateTeamChallengeAsync(id, userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/teams/{id}/challenges/{dto.Id}", dto));
        })
        .RequireAuthorization()
        .WithTags(ApiTags.Community);

        return app;
    }
}
