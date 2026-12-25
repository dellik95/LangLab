using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Knowledge.Application;

public static class KnowledgeModuleEndpoints
{
    public static IEndpointRouteBuilder MapKnowledgeModule(this IEndpointRouteBuilder app)
    {
        app.MapModuleEndpoints(typeof(KnowledgeModuleEndpoints).Assembly);
        return app;
    }
}
