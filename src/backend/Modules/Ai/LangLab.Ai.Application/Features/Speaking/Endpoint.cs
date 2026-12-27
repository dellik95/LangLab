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

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class SpeakingEndpoint : IEndpoint
{
    private const int DefaultAttemptListLimit = 20;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.SpeakingPromptsRoute, async (
            string? language,
            string? locale,
            ListSpeakingPromptsQueryHandler handler) =>
            Results.Ok(await handler.HandleAsync(language, locale)))
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeakingPrompts")
        .Produces<IReadOnlyList<SpeakingPromptDto>>(StatusCodes.Status200OK);

        group.MapGet(AiRoutes.SpeechAttemptsRoute, async (
            int? limit,
            ListSpeakingAttemptsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultAttemptListLimit, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("ListAiSpeechAttempts")
        .Produces<IReadOnlyList<SpeechAttemptSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.SpeechAttemptsRoute, async (
            CreateSpeechAttemptRequest request,
            CreateSpeakingAttemptCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.SpeechAttemptsRoute}/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.SpeakingCoach)
        .WithName("CreateAiSpeechAttempt")
        .Produces<SpeechAttemptDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet(AiRoutes.SpeechAttemptByIdRoute, async (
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

        group.MapGet(AiRoutes.SpeechAttemptAudioRoute, async (
            Guid id,
            GetSpeakingAudioQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            if (outcome.Value is SpeechAudioPayload audio)
            {
                httpContext.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
                return Results.File(audio.Data, audio.ContentType);
            }

            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireEntitlement(EntitlementKeys.AiPronunciation)
        .WithName("GetAiSpeechAttemptAudio")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete(AiRoutes.SpeechAttemptAudioRoute, async (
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
    }
}
