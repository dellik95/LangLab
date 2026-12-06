using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class PracticeEndpoints
{
    public const string PracticeOverviewRoute = "/api/practice/overview";
    public const string ExerciseCheckRoute = "/api/exercises/{id:guid}/check";
    public const string SessionsRoute = "/api/exercise-sessions";
    public const string SessionByIdRoute = "/api/exercise-sessions/{id:guid}";
    public const string SessionAnswersRoute = "/api/exercise-sessions/{id:guid}/answers";
    public const string SessionSkipRoute = "/api/exercise-sessions/{id:guid}/skip";
    public const string SessionItemAudioRoute = "/api/exercise-sessions/{id:guid}/items/{itemId:guid}/audio";
    public const string SessionItemTranscriptRoute = "/api/exercise-sessions/{id:guid}/items/{itemId:guid}/transcript";
    public const string SessionCompleteRoute = "/api/exercise-sessions/{id:guid}/complete";
    public const string SessionRetryErrorsRoute = "/api/exercise-sessions/{id:guid}/retry-errors";
    public const string MyMistakesRoute = "/api/me/mistakes";
    public const string StartMistakesSessionRoute = "/api/me/mistakes/session";

    public static IEndpointRouteBuilder MapPracticeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(PracticeOverviewRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            PracticeSessionHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var overview = await handler.GetOverviewAsync(userId, prefs, ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetPracticeOverview")
        .WithTags(ApiTags.Practice)
        .Produces<PracticeOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapPost(ExerciseCheckRoute, async (
            Guid id,
            CheckExerciseRequest request,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CheckSingleExerciseAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CheckSingleExercise")
        .WithTags(ApiTags.Practice)
        .Produces<GradeResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(SessionsRoute, async (
            StartExerciseSessionRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var outcome = await handler.StartSessionAsync(userId, request ?? new StartExerciseSessionRequest(), prefs, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/exercise-sessions/{dto.SessionId}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("StartExerciseSession")
        .WithTags(ApiTags.Practice)
        .Produces<ExerciseSessionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(SessionByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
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
        .WithName("GetExerciseSession")
        .WithTags(ApiTags.Practice)
        .Produces<ExerciseSessionDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(SessionAnswersRoute, async (
            Guid id,
            SubmitSessionAnswerRequest request,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.SubmitAnswerAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SubmitExerciseSessionAnswer")
        .WithTags(ApiTags.Practice)
        .Produces<SubmitSessionAnswerResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(SessionSkipRoute, async (
            Guid id,
            SkipSessionItemRequest request,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.SkipItemAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SkipExerciseSessionItem")
        .WithTags(ApiTags.Practice)
        .Produces<SkipSessionItemResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet(SessionItemAudioRoute, async (
            Guid id,
            Guid itemId,
            string? voice,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var sourceOutcome = await handler.GetDictationAudioSourceAsync(userId, id, itemId, ct);
            if (sourceOutcome.Value is not DictationTranscriptDto source)
            {
                return sourceOutcome.ToHttpResult(httpContext, Results.Ok);
            }

            var audioBytes = await speechService.SynthesizeAsync(
                new SynthesizeSpeechRequest(source.Transcript, source.TargetLanguage, voice),
                ct);
            if (audioBytes is null || audioBytes.Length == 0)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            httpContext.Response.Headers.CacheControl = "private, max-age=86400";
            return Results.File(audioBytes, SpeechSynthesisService.ContentType);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetDictationItemAudio")
        .WithTags(ApiTags.Practice)
        .Produces(StatusCodes.Status200OK, contentType: "audio/mpeg")
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        app.MapGet(SessionItemTranscriptRoute, async (
            Guid id,
            Guid itemId,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetDictationAudioSourceAsync(userId, id, itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetDictationItemTranscript")
        .WithTags(ApiTags.Practice)
        .Produces<DictationTranscriptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(SessionCompleteRoute, async (
            Guid id,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var outcome = await handler.CompleteSessionAsync(userId, id, prefs, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CompleteExerciseSession")
        .WithTags(ApiTags.Practice)
        .Produces<CompleteSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(SessionRetryErrorsRoute, async (
            Guid id,
            ICurrentUser currentUser,
            PracticeSessionHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.RetryErrorsAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/exercise-sessions/{dto.SessionId}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RetryExerciseSessionErrors")
        .WithTags(ApiTags.Practice)
        .Produces<ExerciseSessionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- Smart Mistakes Review & Micro-Sessions (#123 [UX02]) ---

        app.MapGet(MyMistakesRoute, async (
            string? language,
            int? limit,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            SmartMistakesHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var queue = await handler.GetQueueAsync(userId, context.ActiveTargetLanguage, limit ?? 30, ct);
            return Results.Ok(queue);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.PracticeUnlimited)
        .WithName("GetMyMistakes")
        .WithTags(ApiTags.Practice)
        .Produces<MistakesQueueDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(StartMistakesSessionRoute, async (
            StartMistakesSessionRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            SmartMistakesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, request?.TargetLanguage, ct);
            var outcome = await handler.StartMicroSessionAsync(
                userId,
                context.ActiveTargetLanguage,
                request?.MaxItems,
                ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/exercise-sessions/{dto.SessionId}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.PracticeUnlimited)
        .WithName("StartMistakesMicroSession")
        .WithTags(ApiTags.Practice)
        .Produces<ExerciseSessionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
