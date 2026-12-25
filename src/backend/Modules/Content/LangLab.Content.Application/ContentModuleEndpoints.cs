using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Content.Application;

public static class ContentModuleEndpoints
{
    public static IEndpointRouteBuilder MapContentModule(this IEndpointRouteBuilder app) =>
        app.MapModuleEndpoints(typeof(ContentModuleEndpoints).Assembly);
}
