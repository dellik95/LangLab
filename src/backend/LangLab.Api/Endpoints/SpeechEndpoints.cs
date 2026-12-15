using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Speech;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class SpeechEndpoints
{
    public const string VoicesRoute = "/api/speech/voices";
    public const string SynthesizeRoute = "/api/speech/synthesize";
    public const string LexemeAudioRoute = "/api/audio/lexemes/{id:guid}";
    public const string AdminPrewarmCourseRoute = "/api/admin/speech/prewarm-course/{courseId:guid}";

    public static IEndpointRouteBuilder MapSpeechEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(VoicesRoute, async (
            string? language,
            SpeechSynthesisService speechService,
            CancellationToken ct) =>
            Results.Ok(await speechService.GetVoicesAsync(language, ct)))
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

            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(playback);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetLexemeAudio")
        .WithTags(ApiTags.Speech)
        .Produces<LangLab.Content.Contracts.SpeechPlaybackUrl>()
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

            httpContext.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(playback);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SynthesizeSpeech")
        .WithTags(ApiTags.Speech)
        .Produces<LangLab.Content.Contracts.SpeechPlaybackUrl>()
        .Produces(StatusCodes.Status400BadRequest)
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
