using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static partial class AiEndpoints
{
    private static void MapTutorAndGeneratorEndpoints(RouteGroupBuilder group)
    {
        // --- AI Tutor (#40 [A03]) ---

        group.MapGet(ConversationsRoute, async (
            int? limit,
            ListConversationsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? 25, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ListAiConversations")
        .Produces<IReadOnlyList<AiConversationSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(ConversationsRoute, async (
            CreateAiConversationRequest? request,
            IUserLearningContextReader contextReader,
            CreateConversationCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var effectiveRequest = request ?? new CreateAiConversationRequest();
            if (string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) || string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage))
            {
                var userCtx = await contextReader.GetAsync(userId, effectiveRequest.TargetLanguage, ct);
                effectiveRequest = effectiveRequest with
                {
                    TargetLanguage = string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage) ? userCtx.ActiveTargetLanguage : effectiveRequest.TargetLanguage,
                    LevelCode = string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) ? userCtx.LevelCode : effectiveRequest.LevelCode
                };
            }

            var outcome = await handler.HandleAsync(userId, effectiveRequest, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ConversationsRoute}/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("CreateAiConversation")
        .Produces<AiConversationSummaryDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet(ConversationMessagesRoute, async (
            Guid id,
            GetConversationQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetAiConversationMessages")
        .Produces<AiConversationDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(ConversationMessagesRoute, async (
            Guid id,
            SendTutorMessageRequest request,
            SendMessageCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.ClientMessageId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { ClientMessageId = headerIdempotencyKey.Trim() }
                : request;

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("SendAiTutorMessage")
        .Produces<SendTutorMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapDelete(ConversationByIdRoute, async (
            Guid id,
            DeleteConversationCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("DeleteAiConversation")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Personal Exercise Generator (#41 [A04]) ---

        group.MapGet(ExerciseSetsRoute, async (
            int? limit,
            ListExerciseSetsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("ListAiExerciseSets")
        .Produces<IReadOnlyList<ExerciseSetSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(ExerciseSetsRoute, async (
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
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ExerciseSetsRoute}/{dto.Job.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("GenerateAiExerciseSet")
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet(ExerciseSetByIdRoute, async (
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

        group.MapPost(ExerciseSetStartRoute, async (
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

        group.MapPost(ExerciseSetSubmitReviewRoute, async (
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
