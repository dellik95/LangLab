using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class ProgressEndpoints
{
    public const string DashboardRoute = "/api/me/dashboard";
    public const string ProgressRoute = "/api/me/progress";
    public const string RewardsSummaryRoute = "/api/me/rewards/summary";
    public const string LessonPositionRoute = "/api/me/lessons/{id:guid}/position";
    public const string LessonCompleteRoute = "/api/me/lessons/{id:guid}/complete";

    public static IEndpointRouteBuilder MapProgressEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(DashboardRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            StudentProgressHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var dashboard = await handler.GetDashboardAsync(userId, prefs, ct);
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
            StudentProgressHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var overview = await handler.GetProgressOverviewAsync(userId, period, prefs, ct);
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
            StudentProgressHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var summary = await handler.GetRewardsSummaryAsync(userId, prefs, ct);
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
            IUserLearningContextReader contextReader,
            StudentProgressHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var outcome = await handler.RecordPositionAsync(userId, id, request, prefs, ct);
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
            IUserLearningContextReader contextReader,
            StudentProgressHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var outcome = await handler.CompleteLessonAsync(userId, id, request ?? new CompleteLessonRequest(), prefs, ct);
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
