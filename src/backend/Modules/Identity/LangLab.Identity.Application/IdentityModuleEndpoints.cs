using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application;

public static class IdentityModuleEndpoints
{
    public static IEndpointRouteBuilder MapIdentityModule(this IEndpointRouteBuilder app) =>
        app.MapModuleEndpoints(typeof(IdentityModuleEndpoints).Assembly);
}
