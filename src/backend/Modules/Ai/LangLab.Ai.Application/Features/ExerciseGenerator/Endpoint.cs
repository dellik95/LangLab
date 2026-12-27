using LangLab.Ai.Application.Common;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed class ExerciseGeneratorEndpoint : IEndpoint
{
    private const int DefaultSetListLimit = 20;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.ExerciseSetsRoute, async (
            int? limit,
            ListExerciseSetsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultSetListLimit, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("ListAiExerciseSets")
        .Produces<IReadOnlyList<ExerciseSetSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.ExerciseSetsRoute, async (
            GenerateExerciseSetRequest request,
            IUserLearningContextReader contextReader,
            GenerateExerciseSetCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.RequestId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { RequestId = headerIdempotencyKey.Trim() }
                : request;

            if (string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) || string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage))
            {
                var userCtx = await contextReader.GetAsync(userId, effectiveRequest.TargetLanguage, ct);
                effectiveRequest = effectiveRequest with
                {
                    TargetLanguage = string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage) ? userCtx.ActiveTargetLanguage : effectiveRequest.TargetLanguage,
                    LevelCode = string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) ? userCtx.LevelCode : effectiveRequest.LevelCode
                };
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.ExerciseSetsRoute}/{dto.Job.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.ExerciseGenerator)
        .WithName("GenerateAiExerciseSet")
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet(AiRoutes.ExerciseSetByIdRoute, async (
            Guid id,
            GetExerciseSetQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("GetAiExerciseSet")
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(AiRoutes.ExerciseSetStartRoute, async (
            Guid id,
            StartExerciseSetRequest? request,
            StartPrivateSessionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var startKey = !string.IsNullOrWhiteSpace(request?.StartRequestKey)
                ? request.StartRequestKey
                : httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();

            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, startKey, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("StartAiExerciseSetSession")
        .Produces<StartExerciseSetResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(AiRoutes.ExerciseSetSubmitReviewRoute, async (
            Guid id,
            SubmitForEditorialReviewCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("SubmitAiExerciseSetForReview")
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
