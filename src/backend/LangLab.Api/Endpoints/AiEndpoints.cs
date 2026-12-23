using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static partial class AiEndpoints
{
    public const string TranslationsRoute = "/api/ai/translations";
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

    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        var aiGroup = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        MapTranslationQuotaAndSafetyEndpoints(aiGroup);
        MapTutorAndGeneratorEndpoints(aiGroup);
        MapRoleplayAndWritingEndpoints(aiGroup);
        MapStudyPlanSpeakingAndPlacementEndpoints(aiGroup);

        return app;
    }

    private static void MapTranslationQuotaAndSafetyEndpoints(RouteGroupBuilder group)
    {
        static async Task<IResult> HandleTranslateAsync(
            TranslateTextRequest request,
            IUserLearningContextReader contextReader,
            IContextualTranslator translator,
            HttpContext httpContext,
            CancellationToken ct)
        {
            var userId = httpContext.GetRequiredUserId();
            httpContext.Response.Headers.CacheControl = "private, no-store";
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
            var outcome = await translator.TranslateAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        }

        group.MapPost(TranslationsRoute, HandleTranslateAsync)
            .WithName("CreateAiTranslation")
            .Produces<TranslationResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost(TranslationsRoute + "/batch", async (TranslateTextRequest[] inputs, IUserLearningContextReader context,
            ResolveTranslationBatchCommandHandler handler, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "private, no-store";
            if (!TranslateTextRequest.IsValidBatch(inputs)) return ApiOutcomeMapper.InvalidRequest(http, "Invalid translation batch.");
            var owner = http.GetRequiredUserId();
            if (inputs.Any(x => string.IsNullOrWhiteSpace(x.LevelCode)))
            {
                var learner = await context.GetAsync(owner, targetLanguageOverride: null, ct);
                inputs = inputs.Select(x => string.IsNullOrWhiteSpace(x.LevelCode) ? x with { LevelCode = learner.LevelCode } : x).ToArray();
            }
            var results = await handler.HandleAsync(owner, inputs, ApiOutcomeMapper.ResolveTraceId(http), ct);
            return Results.Ok(results.Select(x => x.Value is TranslationResultDto result
                ? new TranslationBatchItem(result, null)
                : new TranslationBatchItem(null, ((DomainFailure)x.Value!).GetCode())));
        }).WithName("BatchTranslate");

        group.MapGet(MyTranslationsRoute, async (
            int? limit,
            GetTranslationHistoryQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            httpContext.Response.Headers.CacheControl = "private, no-store";
            var history = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(history);
        })
        .WithName("GetMyTranslations")
        .Produces<IReadOnlyList<TranslationHistoryItemDto>>(StatusCodes.Status200OK);

        group.MapDelete(MyTranslationByIdRoute, async (
            Guid id,
            DeleteHistoryItemCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .WithName("DeleteMyTranslation")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(QuotaRoute, async (
            string? agentKey,
            GetAiQuotaQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var quota = await handler.HandleAsync(
                httpContext.GetRequiredUserId(),
                string.IsNullOrWhiteSpace(agentKey) ? AiAgentKeys.Translator : agentKey,
                ct);
            return Results.Ok(quota);
        })
        .WithName("GetAiQuota")
        .Produces<AiQuotaSummaryDto>(StatusCodes.Status200OK);

        group.MapPost(ReportsRoute, async (
            SubmitAiReportRequest request,
            AiSafetyReportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ReportsRoute}/{dto.Id}", dto));
        })
        .WithName("SubmitAiSafetyReport")
        .Produces<AiReportDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
