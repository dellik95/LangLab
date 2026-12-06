using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Placement;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Writing;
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

    // AI Roleplay (#88 [AI1])
    public const string RoleplayScenariosRoute = "/api/ai/roleplays/scenarios";
    public const string RoleplaysRoute = "/api/ai/roleplays";
    public const string RoleplayByIdRoute = "/api/ai/roleplays/{id:guid}";
    public const string RoleplayMessagesRoute = "/api/ai/roleplays/{id:guid}/messages";
    public const string RoleplayFinishRoute = "/api/ai/roleplays/{id:guid}/finish";

    // AI Writing Review (#89 [AI2])
    public const string WritingReviewsRoute = "/api/ai/writing-reviews";
    public const string WritingReviewByIdRoute = "/api/ai/writing-reviews/{id:guid}";

    // AI Personalized Study Plan (#43 [A06])
    public const string CurrentStudyPlanRoute = "/api/me/study-plans/current";
    public const string GenerateStudyPlanRoute = "/api/me/study-plans/generate";
    public const string AcceptStudyPlanRoute = "/api/me/study-plans/{id:guid}/accept";
    public const string ToggleStudyPlanItemRoute = "/api/me/study-plans/items/{itemId:guid}/toggle";

    // AI Speaking Coach / Pronunciation (#90 [AI3])
    public const string SpeakingPromptsRoute = "/api/ai/speech-attempts/prompts";
    public const string SpeechAttemptsRoute = "/api/ai/speech-attempts";
    public const string SpeechAttemptByIdRoute = "/api/ai/speech-attempts/{id:guid}";
    public const string SpeechAttemptAudioRoute = "/api/ai/speech-attempts/{id:guid}/audio";

    // Onboarding AI Placement Test
    public const string PlacementTestRoute = "/api/ai/placement-test";
    public const string PlacementEvaluateRoute = "/api/ai/placement-test/evaluate";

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

        // --- AI Roleplay (#88 [AI1]) ---

        app.MapGet(RoleplayScenariosRoute, (
            string? language,
            string? locale,
            AiRoleplayHandler handler) =>
        {
            var items = handler.ListScenarios(language, locale);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplayScenarios")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<RoleplayScenarioDto>>(StatusCodes.Status200OK);

        app.MapGet(RoleplaysRoute, async (
            int? limit,
            ICurrentUser currentUser,
            AiRoleplayHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var items = await handler.ListSessionsAsync(userId, limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplaySessions")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<RoleplaySessionSummaryDto>>(StatusCodes.Status200OK);

        app.MapPost(RoleplaysRoute, async (
            StartRoleplayRequest request,
            ICurrentUser currentUser,
            AiRoleplayHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.StartSessionAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/roleplays/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("StartAiRoleplaySession")
        .WithTags(ApiTags.Ai)
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(RoleplayByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiRoleplayHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetSessionAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("GetAiRoleplaySession")
        .WithTags(ApiTags.Ai)
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(RoleplayMessagesRoute, async (
            Guid id,
            SendRoleplayMessageRequest request,
            ICurrentUser currentUser,
            AiRoleplayHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.SendMessageAsync(userId, id, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("SendAiRoleplayMessage")
        .WithTags(ApiTags.Ai)
        .Produces<SendRoleplayMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(RoleplayFinishRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiRoleplayHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.FinishSessionAsync(userId, id, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("FinishAiRoleplaySession")
        .WithTags(ApiTags.Ai)
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Writing Review (#89 [AI2]) ---

        app.MapGet(WritingReviewsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            AiWritingReviewHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var items = await handler.ListReviewsAsync(userId, limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("ListAiWritingReviews")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<WritingReviewSummaryDto>>(StatusCodes.Status200OK);

        app.MapPost(WritingReviewsRoute, async (
            CreateWritingReviewRequest request,
            ICurrentUser currentUser,
            AiWritingReviewHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.CreateReviewAsync(userId, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/writing-reviews/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("CreateAiWritingReview")
        .WithTags(ApiTags.Ai)
        .Produces<WritingReviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet(WritingReviewByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiWritingReviewHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetReviewAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("GetAiWritingReview")
        .WithTags(ApiTags.Ai)
        .Produces<WritingReviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Personalized Study Plan (#43 [A06]) ---

        app.MapGet(CurrentStudyPlanRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            AiStudyPlanHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var overview = await handler.GetCurrentAsync(userId, ctx.ActiveTargetLanguage, ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetCurrentStudyPlan")
        .WithTags(ApiTags.Ai)
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK);

        app.MapPost(GenerateStudyPlanRoute, async (
            GenerateStudyPlanRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var req = request ?? new GenerateStudyPlanRequest();
            var ctx = await contextReader.GetAsync(userId, req.TargetLanguage, ct);
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.GenerateAsync(
                userId,
                req,
                ctx.DailyMinutes,
                ctx.ActiveTargetLanguage,
                traceId,
                ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created(CurrentStudyPlanRoute, dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GenerateStudyPlan")
        .WithTags(ApiTags.Ai)
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(AcceptStudyPlanRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.AcceptAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("AcceptStudyPlan")
        .WithTags(ApiTags.Ai)
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(ToggleStudyPlanItemRoute, async (
            Guid itemId,
            ICurrentUser currentUser,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.ToggleItemAsync(userId, itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ToggleStudyPlanItem")
        .WithTags(ApiTags.Ai)
        .Produces<StudyPlanItemDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

        app.MapGet(SpeakingPromptsRoute, (
            string? language,
            string? locale,
            AiSpeakingHandler handler) =>
            Results.Ok(handler.ListPrompts(language, locale)))
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeakingPrompts")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<SpeakingPromptDto>>(StatusCodes.Status200OK);

        app.MapGet(SpeechAttemptsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            AiSpeakingHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var items = await handler.ListAttemptsAsync(userId, limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeechAttempts")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<SpeechAttemptSummaryDto>>(StatusCodes.Status200OK);

        app.MapPost(SpeechAttemptsRoute, async (
            CreateSpeechAttemptRequest request,
            ICurrentUser currentUser,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.CreateAttemptAsync(userId, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/speech-attempts/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("CreateAiSpeechAttempt")
        .WithTags(ApiTags.Ai)
        .Produces<SpeechAttemptDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet(SpeechAttemptByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetAttemptAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttempt")
        .WithTags(ApiTags.Ai)
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(SpeechAttemptAudioRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetAudioAsync(userId, id, ct);
            if (outcome.Value is SpeechAudioPayload audio)
            {
                httpContext.Response.Headers.CacheControl = "private, no-store";
                return Results.File(audio.Data, audio.ContentType);
            }

            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttemptAudio")
        .WithTags(ApiTags.Ai)
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(SpeechAttemptAudioRoute, async (
            Guid id,
            ICurrentUser currentUser,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.DeleteAudioAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("DeleteAiSpeechAttemptAudio")
        .WithTags(ApiTags.Ai)
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Onboarding AI Placement Test (available to every authenticated learner) ---

        app.MapGet(PlacementTestRoute, (
            string? targetLanguage,
            string? instructionLocale,
            ICurrentUser currentUser,
            AiPlacementHandler handler) =>
        {
            if (currentUser.UserId is null)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(handler.GetTest(targetLanguage, instructionLocale));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetAiPlacementTest")
        .WithTags(ApiTags.Ai)
        .Produces<PlacementTestDto>(StatusCodes.Status200OK);

        app.MapPost(PlacementEvaluateRoute, async (
            EvaluatePlacementRequest request,
            ICurrentUser currentUser,
            AiPlacementHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.EvaluateAsync(userId, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("EvaluateAiPlacementTest")
        .WithTags(ApiTags.Ai)
        .Produces<PlacementEvaluationResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
