using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class ProgressEndpoints : IEndpoint
{
    public const string DashboardRoute = "/api/me/dashboard";
    public const string ProgressRoute = "/api/me/progress";
    public const string RewardsSummaryRoute = "/api/me/rewards/summary";
    public const string LessonPositionRoute = "/api/me/lessons/{id:guid}/position";
    public const string LessonCompleteRoute = "/api/me/lessons/{id:guid}/complete";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapProgressEndpoints(app);

    private static IEndpointRouteBuilder MapProgressEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(DashboardRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetDashboardQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyGoalPoints);
            var dashboard = await handler.HandleAsync(userId, prefs, ct);
            return Results.Ok(dashboard);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyDashboard")
        .WithTags(ApiTags.Progress)
        .Produces<DashboardDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapGet(ProgressRoute, async (
            string? language,
            int? period,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetProgressOverviewQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyGoalPoints);
            var overview = await handler.HandleAsync(userId, period, prefs, ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyProgressOverview")
        .WithTags(ApiTags.Progress)
        .Produces<StudentProgressOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapGet(RewardsSummaryRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetRewardsSummaryQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyGoalPoints);
            var summary = await handler.HandleAsync(userId, prefs, ct);
            return Results.Ok(summary);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyRewardsSummary")
        .WithTags(ApiTags.Progress)
        .Produces<RewardsSummaryDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapPatch(LessonPositionRoute, async (
            Guid id,
            RecordLessonPositionRequest request,
            ICurrentUser currentUser,
            RecordPositionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RecordMyLessonPosition")
        .WithTags(ApiTags.Progress)
        .Produces<LessonPositionResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(LessonCompleteRoute, async (
            Guid id,
            CompleteLessonRequest? request,
            ICurrentUser currentUser,
            CompleteLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request ?? new CompleteLessonRequest(), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CompleteMyLesson")
        .WithTags(ApiTags.Progress)
        .Produces<LessonCompletionResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}

