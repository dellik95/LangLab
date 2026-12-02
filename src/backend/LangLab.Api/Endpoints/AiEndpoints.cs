using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AiEndpoints
{
    public const string TranslationsRoute = "/api/ai/translations";
    public const string TranslateAliasRoute = "/api/ai/translate";
    public const string MyTranslationsRoute = "/api/me/translations";
    public const string MyTranslationByIdRoute = "/api/me/translations/{id:guid}";
    public const string QuotaRoute = "/api/ai/quota";
    public const string ReportsRoute = "/api/ai/reports";

    // AI Tutor (#40 [A03])
    public const string ConversationsRoute = "/api/ai/conversations";
    public const string ConversationByIdRoute = "/api/ai/conversations/{id:guid}";
    public const string ConversationMessagesRoute = "/api/ai/conversations/{id:guid}/messages";

    // Personal Exercise Generator (#41 [A04])
    public const string ExerciseSetsRoute = "/api/ai/exercise-sets";
    public const string ExerciseSetByIdRoute = "/api/ai/exercise-sets/{id:guid}";
    public const string ExerciseSetStartRoute = "/api/ai/exercise-sets/{id:guid}/start";
    public const string ExerciseSetSubmitReviewRoute = "/api/ai/exercise-sets/{id:guid}/submit-review";

    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        async Task<IResult> HandleTranslateAsync(
            TranslateTextRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            ContextualTranslatorHandler handler,
            HttpContext httpContext,
            CancellationToken ct)
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.RequestId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { RequestId = headerIdempotencyKey.Trim() }
                : request;

            if (string.IsNullOrWhiteSpace(effectiveRequest.LevelCode))
            {
                var userCtx = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
                effectiveRequest = effectiveRequest with { LevelCode = userCtx.LevelCode };
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.TranslateAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        }

        app.MapPost(TranslationsRoute, HandleTranslateAsync)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireEntitlement(EntitlementKeys.AiTranslator)
            .WithName("CreateAiTranslation")
            .WithTags(ApiTags.Ai)
            .Produces<TranslationResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(TranslateAliasRoute, HandleTranslateAsync)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireEntitlement(EntitlementKeys.AiTranslator)
            .WithName("TranslateWithAi")
            .WithTags(ApiTags.Ai)
            .Produces<TranslationResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet(MyTranslationsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var history = await handler.GetHistoryAsync(userId, limit ?? 20, ct);
            return Results.Ok(history);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTranslator)
        .WithName("GetMyTranslations")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<TranslationHistoryItemDto>>(StatusCodes.Status200OK);

        app.MapDelete(MyTranslationByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.DeleteHistoryItemAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTranslator)
        .WithName("DeleteMyTranslation")
        .WithTags(ApiTags.Ai)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(QuotaRoute, async (
            string? agentKey,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var quota = await handler.GetQuotaSummaryAsync(
                userId,
                string.IsNullOrWhiteSpace(agentKey) ? AiAgentKeys.Translator : agentKey,
                ct);
            return Results.Ok(quota);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetAiQuota")
        .WithTags(ApiTags.Ai)
        .Produces<AiQuotaSummaryDto>(StatusCodes.Status200OK);

        app.MapPost(ReportsRoute, async (
            SubmitAiReportRequest request,
            ICurrentUser currentUser,
            AiSafetyReportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.SubmitReportAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ReportsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SubmitAiSafetyReport")
        .WithTags(ApiTags.Ai)
        .Produces<AiReportDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        // --- AI Tutor (#40 [A03]) ---

        app.MapGet(ConversationsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            AiTutorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var items = await handler.ListConversationsAsync(userId, limit ?? 25, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ListAiConversations")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<AiConversationSummaryDto>>(StatusCodes.Status200OK);

        app.MapPost(ConversationsRoute, async (
            CreateAiConversationRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            AiTutorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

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

            var outcome = await handler.CreateConversationAsync(userId, effectiveRequest, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ConversationsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("CreateAiConversation")
        .WithTags(ApiTags.Ai)
        .Produces<AiConversationSummaryDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapGet(ConversationMessagesRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiTutorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetConversationAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetAiConversationMessages")
        .WithTags(ApiTags.Ai)
        .Produces<AiConversationDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(ConversationMessagesRoute, async (
            Guid id,
            SendTutorMessageRequest request,
            ICurrentUser currentUser,
            AiTutorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.ClientMessageId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { ClientMessageId = headerIdempotencyKey.Trim() }
                : request;

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.SendMessageAsync(userId, id, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("SendAiTutorMessage")
        .WithTags(ApiTags.Ai)
        .Produces<SendTutorMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapDelete(ConversationByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiTutorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.DeleteConversationAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("DeleteAiConversation")
        .WithTags(ApiTags.Ai)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Personal Exercise Generator (#41 [A04]) ---

        app.MapGet(ExerciseSetsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            ExerciseGeneratorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var items = await handler.ListSetsAsync(userId, limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("ListAiExerciseSets")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<ExerciseSetSummaryDto>>(StatusCodes.Status200OK);

        app.MapPost(ExerciseSetsRoute, async (
            GenerateExerciseSetRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            ExerciseGeneratorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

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
            var outcome = await handler.GenerateSetAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ExerciseSetsRoute}/{dto.Job.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("GenerateAiExerciseSet")
        .WithTags(ApiTags.Ai)
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet(ExerciseSetByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ExerciseGeneratorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetSetAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("GetAiExerciseSet")
        .WithTags(ApiTags.Ai)
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(ExerciseSetStartRoute, async (
            Guid id,
            StartExerciseSetRequest? request,
            ICurrentUser currentUser,
            ExerciseGeneratorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var startKey = !string.IsNullOrWhiteSpace(request?.StartRequestKey)
                ? request.StartRequestKey
                : httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();

            var outcome = await handler.StartPrivateSessionAsync(userId, id, startKey, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("StartAiExerciseSetSession")
        .WithTags(ApiTags.Ai)
        .Produces<StartExerciseSetResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(ExerciseSetSubmitReviewRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ExerciseGeneratorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.SubmitForEditorialReviewAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiExerciseGenerator)
        .WithName("SubmitAiExerciseSetForReview")
        .WithTags(ApiTags.Ai)
        .Produces<ExerciseSetDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
