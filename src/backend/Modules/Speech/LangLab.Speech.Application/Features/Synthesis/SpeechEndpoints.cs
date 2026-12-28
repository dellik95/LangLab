using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Speech.Contracts;
using LangLab.Identity.Contracts;

namespace LangLab.Speech.Application.Features.Synthesis;

public sealed class SpeechEndpoints : IEndpoint
{
    public const string VoicesRoute = "/api/speech/voices";
    public const string SynthesizeRoute = "/api/speech/synthesize";
    public const string LexemeAudioRoute = "/api/audio/lexemes/{id:guid}";
    public const string AdminPrewarmCourseRoute = "/api/admin/speech/prewarm-course/{courseId:guid}";
    private const string BrowserFallbackProvider = "BrowserFallback";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapSpeechEndpoints(app);

    private static IEndpointRouteBuilder MapSpeechEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(VoicesRoute, async (
            string? language,
            ICurrentUser currentUser,
            IFeatureAccessPipeline featureAccess,
            SpeechSynthesisService speechService,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var access = await featureAccess.EvaluateAsync(
                new FeatureAccessContext(userId, RequiredFeature: EntitlementKeys.SpeechNeuralTts),
                ct);
            if (!access.IsAllowed)
            {
                return Results.Ok(new SpeechVoicesResponseDto(false, BrowserFallbackProvider, string.Empty, []));
            }

            return Results.Ok(await speechService.GetVoicesAsync(language, ct));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetSpeechVoices")
        .WithTags(ApiTags.Speech)
        .Produces<SpeechVoicesResponseDto>(StatusCodes.Status200OK);

        app.MapGet(LexemeAudioRoute, async (
            Guid id,
            string? voice,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var (playback, notFound) = await speechService.SynthesizeLexemeAsync(id, voice, ct);
            if (notFound)
            {
                return Results.NotFound();
            }

            if (playback is null)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            httpContext.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
            return Results.Ok(playback);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SpeechNeuralTts)
        .WithName("GetLexemeAudio")
        .WithTags(ApiTags.Speech)
        .Produces<LangLab.Speech.Contracts.SpeechPlaybackUrl>()
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(SynthesizeRoute, async (
            SynthesizeSpeechRequest request,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (!request.HasText())
            {
                return ApiOutcomeMapper.InvalidRequest(httpContext, "Speech text is required.");
            }

            var playback = await speechService.SynthesizeAsync(request, ct);
            if (playback is null)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            httpContext.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
            return Results.Ok(playback);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SpeechNeuralTts)
        .WithName("SynthesizeSpeech")
        .WithTags(ApiTags.Speech)
        .Produces<LangLab.Speech.Contracts.SpeechPlaybackUrl>()
        .Produces(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(AdminPrewarmCourseRoute, async (
            Guid courseId,
            SpeechSynthesisService speechService,
            CancellationToken ct) =>
        {
            var result = await speechService.PrewarmCourseAsync(courseId, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("PrewarmCourseSpeechAudio")
        .WithTags(ApiTags.Speech)
        .Produces<SpeechPrewarmResultDto>(StatusCodes.Status200OK);

        return app;
    }
}

