using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Speech.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed partial class PracticeEndpoints
{
    private static void MapSessionMedia(IEndpointRouteBuilder app)
    {
        app.MapGet(SessionItemAudioRoute, async (
            Guid id,
            Guid itemId,
            string? voice,
            ICurrentUser currentUser,
            GetDictationAudioSourceQueryHandler handler,
            ISpeechSynthesizer speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var sourceOutcome = await handler.HandleAsync(userId, id, itemId, ct);
            if (sourceOutcome.Value is not DictationTranscriptDto source)
            {
                return sourceOutcome.ToHttpResult(httpContext, Results.Ok);
            }

            var playback = await speechService.SynthesizeAsync(
                new SynthesizeSpeechRequest(source.Transcript, source.TargetLanguage, voice),
                ct);
            if (playback is null)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(playback);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SpeechNeuralTts)
        .WithName("GetDictationItemAudio")
        .WithTags(ApiTags.Practice)
        .Produces<SpeechPlaybackUrl>()
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        app.MapGet(SessionItemTranscriptRoute, async (
            Guid id,
            Guid itemId,
            ICurrentUser currentUser,
            GetDictationAudioSourceQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetDictationItemTranscript")
        .WithTags(ApiTags.Practice)
        .Produces<DictationTranscriptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

