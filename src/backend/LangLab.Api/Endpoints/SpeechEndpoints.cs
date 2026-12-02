using LangLab.Api.Constants;
using LangLab.Api.Speech;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class SpeechEndpoints
{
    public const string VoicesRoute = "/api/speech/voices";
    public const string SynthesizeRoute = "/api/speech/synthesize";
    public const string AdminPrewarmCourseRoute = "/api/admin/speech/prewarm-course/{courseId:guid}";

    public static IEndpointRouteBuilder MapSpeechEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(VoicesRoute, (SpeechSynthesisService speechService) =>
            Results.Ok(speechService.GetVoices()))
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetSpeechVoices")
        .WithTags(ApiTags.Speech)
        .Produces<SpeechVoicesResponseDto>(StatusCodes.Status200OK);

        app.MapPost(SynthesizeRoute, async (
            SynthesizeSpeechRequest request,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Text))
            {
                return Results.BadRequest();
            }

            var audioBytes = await speechService.SynthesizeAsync(request, ct);
            if (audioBytes is null || audioBytes.Length == 0)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            httpContext.Response.Headers.CacheControl = "private, max-age=86400";
            return Results.File(audioBytes, SpeechSynthesisService.ContentType);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SynthesizeSpeech")
        .WithTags(ApiTags.Speech)
        .Produces(StatusCodes.Status200OK, contentType: "audio/mpeg")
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
