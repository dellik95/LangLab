using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Speech.Application;

public static class SpeechModuleEndpoints
{
    public static IEndpointRouteBuilder MapSpeechModule(this IEndpointRouteBuilder app) =>
        app.MapModuleEndpoints(typeof(SpeechModuleEndpoints).Assembly);
}
