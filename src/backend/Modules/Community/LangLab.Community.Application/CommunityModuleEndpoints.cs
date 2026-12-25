using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Community.Application;

public static class CommunityModuleEndpoints
{
    public static IEndpointRouteBuilder MapCommunityModule(this IEndpointRouteBuilder app) =>
        app.MapModuleEndpoints(typeof(CommunityModuleEndpoints).Assembly);
}
