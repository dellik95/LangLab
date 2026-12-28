using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed partial class PracticeEndpoints
{
    private static void MapOverview(IEndpointRouteBuilder app)
    {
        app.MapGet(PracticeOverviewRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            RefreshPracticeOverviewCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyGoalPoints);
            var overview = await handler.HandleAsync(userId, prefs, ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetPracticeOverview")
        .WithTags(ApiTags.Practice)
        .Produces<PracticeOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapPost(ExerciseCheckRoute, async (
            Guid id,
            CheckExerciseRequest request,
            CheckSingleExerciseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CheckSingleExercise")
        .WithTags(ApiTags.Practice)
        .Produces<GradeResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

