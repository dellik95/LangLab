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
            GetCurrentStudyPlanQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var ctx = await contextReader.GetAsync(userId, language, ct);
            var overview = await handler.HandleAsync(userId, ctx.ActiveTargetLanguage, ct);
            return Results.Ok(overview);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetCurrentStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK);

        group.MapPost(GenerateStudyPlanRoute, async (
            GenerateStudyPlanRequest? request,
            IUserLearningContextReader contextReader,
            GenerateStudyPlanCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var req = request ?? new GenerateStudyPlanRequest();
            var ctx = await contextReader.GetAsync(userId, req.TargetLanguage, ct);
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(
                userId,
                req,
                ctx.DailyMinutes,
                ctx.ActiveTargetLanguage,
                traceId,
                ct,
                ctx.Goals,
                ctx.Interests);
            return outcome.ToHttpResult(httpContext, dto => Results.Created(CurrentStudyPlanRoute, dto));
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GenerateStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost(AcceptStudyPlanRoute, async (
            Guid id,
            AcceptStudyPlanCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("AcceptStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(ToggleStudyPlanItemRoute, async (
            Guid itemId,
            ToggleStudyPlanItemCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ToggleStudyPlanItem")
        .Produces<StudyPlanItemDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

        group.MapGet(SpeakingPromptsRoute, async (
            string? language,
            string? locale,
            ListSpeakingPromptsQueryHandler handler) =>
            Results.Ok(await handler.HandleAsync(language, locale)))
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeakingPrompts")
        .Produces<IReadOnlyList<SpeakingPromptDto>>(StatusCodes.Status200OK);

        group.MapGet(SpeechAttemptsRoute, async (
            int? limit,
            ListSpeakingAttemptsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeechAttempts")
        .Produces<IReadOnlyList<SpeechAttemptSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(SpeechAttemptsRoute, async (
            CreateSpeechAttemptRequest request,
            CreateSpeakingAttemptCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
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
            GetSpeakingAttemptQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttempt")
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(SpeechAttemptAudioRoute, async (
            Guid id,
            GetSpeakingAudioQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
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
            DeleteSpeakingAudioCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("DeleteAiSpeechAttemptAudio")
        .Produces<SpeechAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Onboarding AI Placement Test (available to every authenticated learner) ---

        group.MapGet(PlacementTestRoute, async (
            string? targetLanguage,
            string? instructionLocale,
            GetPlacementTestQueryHandler handler) =>
            Results.Ok(await handler.HandleAsync(targetLanguage, instructionLocale)))
        .WithName("GetAiPlacementTest")
        .Produces<PlacementTestDto>(StatusCodes.Status200OK);

        group.MapPost(PlacementEvaluateRoute, async (
            EvaluatePlacementRequest request,
            EvaluatePlacementTestCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithName("EvaluateAiPlacementTest")
        .Produces<PlacementEvaluationResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
