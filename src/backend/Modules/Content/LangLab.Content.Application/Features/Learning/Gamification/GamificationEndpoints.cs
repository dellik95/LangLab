using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Learning.Gamification;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Learning.Gamification;

public sealed class GamificationEndpoints : IEndpoint
{
    public const string MyAchievementsRoute = "/api/me/achievements";
    public const string MyTodayChallengesRoute = "/api/me/challenges/today";
    public const string AdminRewardRulesRoute = "/api/admin/gamification/rules";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapGamificationEndpoints(app);

    private static IEndpointRouteBuilder MapGamificationEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(MyAchievementsRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            RefreshAchievementsCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(ctx.Timezone, ctx.ActiveTargetLanguage, ctx.DailyGoalPoints);
            var dto = await handler.HandleAsync(userId, prefs, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyAchievements")
        .WithTags(ApiTags.Gamification)
        .Produces<AchievementsOverviewDto>(StatusCodes.Status200OK);

        app.MapGet(MyTodayChallengesRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            RefreshDailyChallengesCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(ctx.Timezone, ctx.ActiveTargetLanguage, ctx.DailyGoalPoints);
            var dto = await handler.HandleAsync(userId, prefs, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyTodayChallenges")
        .WithTags(ApiTags.Gamification)
        .Produces<TodayChallengesDto>(StatusCodes.Status200OK);

        app.MapGet(AdminRewardRulesRoute, async (
            GetRewardRulesQueryHandler handler,
            CancellationToken ct) =>
        {
            var versions = await handler.HandleAsync(ct);
            return Results.Ok(versions);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminRewardRuleVersions")
        .WithTags(ApiTags.Gamification)
        .Produces<IReadOnlyList<RewardRuleVersionDto>>(StatusCodes.Status200OK);

        app.MapPost(AdminRewardRulesRoute, async (
            CreateRewardRuleVersionRequest request,
            CreateRewardRuleVersionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created(AdminRewardRulesRoute, dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminRewardRuleVersion")
        .WithTags(ApiTags.Gamification)
        .Produces<RewardRuleVersionDto>(StatusCodes.Status201Created);

        return app;
    }
}

