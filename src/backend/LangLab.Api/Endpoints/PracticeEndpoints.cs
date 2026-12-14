using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static partial class PracticeEndpoints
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
        MapOverview(app);
        MapSessions(app);
        MapAnswers(app);
        MapSessionMedia(app);
        MapCompletion(app);
        MapMistakes(app);
        return app;
    }
}
