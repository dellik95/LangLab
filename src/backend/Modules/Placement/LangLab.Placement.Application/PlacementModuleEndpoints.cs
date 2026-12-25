using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Placement.Application;

public static class PlacementModuleEndpoints
{
    public static IEndpointRouteBuilder MapPlacementModule(this IEndpointRouteBuilder app)
    {
        app.MapModuleEndpoints(typeof(PlacementModuleEndpoints).Assembly);
        return app;
    }
}
