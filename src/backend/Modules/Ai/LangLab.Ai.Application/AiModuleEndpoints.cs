using LangLab.Ai.Application.Features.Tutor;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application;

public static class AiModuleEndpoints
{
    public static IEndpointRouteBuilder MapAiModule(this IEndpointRouteBuilder app)
    {
        app.MapModuleEndpoints(typeof(AiModuleEndpoints).Assembly);
        app.MapHub<AiTutorHub>(AiTutorHub.HubRoute);
        return app;
    }
}
