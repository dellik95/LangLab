using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Translation.Application;

public static class TranslationModuleEndpoints
{
    public static IEndpointRouteBuilder MapTranslationModule(this IEndpointRouteBuilder app)
    {
        app.MapModuleEndpoints(typeof(TranslationModuleEndpoints).Assembly);
        return app;
    }
}
