using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Placement;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class PlacementEndpoints
{
    public const string StartPlacementRoute = "/api/me/placement";
    public const string LatestPlacementRoute = "/api/me/placement/latest";
    public const string SubmitPlacementAnswerRoute = "/api/me/placement/{id:guid}/answers";
    public const string FinishPlacementRoute = "/api/me/placement/{id:guid}/finish";

    public static IEndpointRouteBuilder MapPlacementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(StartPlacementRoute, async (
            StartPlacementAttemptRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            StartOrResumePlacementAttemptCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var req = request ?? new StartPlacementAttemptRequest();
            if (string.IsNullOrWhiteSpace(req.TargetLanguage))
            {
                var ctx = await contextReader.GetAsync(userId, null, ct);
                req = req with { TargetLanguage = ctx.ActiveTargetLanguage };
            }

            var dto = await handler.HandleAsync(userId, req, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("StartAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK);

        app.MapPost(SubmitPlacementAnswerRoute, async (
            Guid id,
            SubmitPlacementAnswerRequest request,
            ICurrentUser currentUser,
            SubmitPlacementAnswerCommandHandler handler,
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
        .WithName("SubmitAdaptivePlacementAnswer")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(FinishPlacementRoute, async (
            Guid id,
            FinishPlacementAttemptRequest? request,
            ICurrentUser currentUser,
            FinishPlacementAttemptCommandHandler handler,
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
        .WithName("FinishAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LatestPlacementRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetLatestPlacementAttemptQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var latest = await handler.HandleAsync(userId, ctx.ActiveTargetLanguage, ct);
            return latest is null ? Results.NoContent() : Results.Ok(latest);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetLatestAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
