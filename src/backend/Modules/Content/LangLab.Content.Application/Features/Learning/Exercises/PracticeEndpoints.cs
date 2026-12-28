using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed partial class PracticeEndpoints : IEndpoint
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

    public int Order => -1;

    public void MapEndpoint(IEndpointRouteBuilder app) => MapPracticeEndpoints(app);

    private static IEndpointRouteBuilder MapPracticeEndpoints(IEndpointRouteBuilder app)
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

