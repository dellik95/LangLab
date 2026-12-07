using LangLab.Ai.Application.Placement;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Contracts;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static partial class AiEndpoints
{
    private static void MapStudyPlanSpeakingAndPlacementEndpoints(RouteGroupBuilder group)
    {
        // --- AI Personalized Study Plan (#43 [A06]) ---

        group.MapGet(CurrentStudyPlanRoute, async (
            string? language,
            IUserLearningContextReader contextReader,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var ctx = await contextReader.GetAsync(userId, language, ct);
            var overview = await handler.GetCurrentAsync(userId, ctx.ActiveTargetLanguage, ct);
            return Results.Ok(overview);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetCurrentStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK);

        group.MapPost(GenerateStudyPlanRoute, async (
            GenerateStudyPlanRequest? request,
            IUserLearningContextReader contextReader,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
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
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GenerateStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost(AcceptStudyPlanRoute, async (
            Guid id,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.AcceptAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("AcceptStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(ToggleStudyPlanItemRoute, async (
            Guid itemId,
            AiStudyPlanHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ToggleItemAsync(httpContext.GetRequiredUserId(), itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ToggleStudyPlanItem")
        .Produces<StudyPlanItemDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

        group.MapGet(SpeakingPromptsRoute, (
            string? language,
            string? locale,
            AiSpeakingHandler handler) =>
            Results.Ok(handler.ListPrompts(language, locale)))
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeakingPrompts")
        .Produces<IReadOnlyList<SpeakingPromptDto>>(StatusCodes.Status200OK);

        group.MapGet(SpeechAttemptsRoute, async (
            int? limit,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.ListAttemptsAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeechAttempts")
        .Produces<IReadOnlyList<SpeechAttemptSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(SpeechAttemptsRoute, async (
            CreateSpeechAttemptRequest request,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.CreateAttemptAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/speech-attempts/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("CreateAiSpeechAttempt")
        .Produces<SpeechAttemptDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet(SpeechAttemptByIdRoute, async (
            Guid id,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetAttemptAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttempt")
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(SpeechAttemptAudioRoute, async (
            Guid id,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetAudioAsync(httpContext.GetRequiredUserId(), id, ct);
            if (outcome.Value is SpeechAudioPayload audio)
            {
                httpContext.Response.Headers.CacheControl = "private, no-store";
                return Results.File(audio.Data, audio.ContentType);
            }

            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttemptAudio")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete(SpeechAttemptAudioRoute, async (
            Guid id,
            AiSpeakingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteAudioAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("DeleteAiSpeechAttemptAudio")
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Onboarding AI Placement Test (available to every authenticated learner) ---

        group.MapGet(PlacementTestRoute, (
            string? targetLanguage,
            string? instructionLocale,
            AiPlacementHandler handler) =>
            Results.Ok(handler.GetTest(targetLanguage, instructionLocale)))
        .WithName("GetAiPlacementTest")
        .Produces<PlacementTestDto>(StatusCodes.Status200OK);

        group.MapPost(PlacementEvaluateRoute, async (
            EvaluatePlacementRequest request,
            AiPlacementHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.EvaluateAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithName("EvaluateAiPlacementTest")
        .Produces<PlacementEvaluationResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
