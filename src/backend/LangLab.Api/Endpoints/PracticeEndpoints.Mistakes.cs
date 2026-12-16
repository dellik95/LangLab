using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static partial class PracticeEndpoints
{
    private static void MapMistakes(IEndpointRouteBuilder app)
    {
        // --- Smart Mistakes Review & Micro-Sessions (#123 [UX02]) ---

        app.MapGet(MyMistakesRoute, async (
            string? language,
            int? limit,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetMistakeQueueQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var queue = await handler.HandleAsync(userId, context.ActiveTargetLanguage, limit ?? 30, ct);
            return Results.Ok(queue);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.PracticeUnlimited)
        .WithName("GetMyMistakes")
        .WithTags(ApiTags.Practice)
        .Produces<MistakesQueueDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(StartMistakesSessionRoute, async (
            StartMistakesSessionRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            StartMicroSessionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, request?.TargetLanguage, ct);
            var outcome = await handler.HandleAsync(
                userId,
                context.ActiveTargetLanguage,
                request?.MaxItems,
                ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/exercise-sessions/{dto.SessionId}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.PracticeUnlimited)
        .WithName("StartMistakesMicroSession")
        .WithTags(ApiTags.Practice)
        .Produces<ExerciseSessionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
