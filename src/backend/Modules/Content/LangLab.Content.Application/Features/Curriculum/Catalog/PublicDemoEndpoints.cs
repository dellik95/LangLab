using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Content.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed class PublicDemoEndpoints : IEndpoint
{
    public const string LanguageDemoRoute = "/api/public/demo/languages/{code}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapPublicDemoEndpoints(app);

    private static IEndpointRouteBuilder MapPublicDemoEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(LanguageDemoRoute, async (
            string code,
            IPublicDemoReader catalog,
            CancellationToken ct) =>
        {
            var demo = await catalog.GetDemoAsync(code, ct);
            return demo is null ? Results.NotFound(new { detail = $"Language '{code}' is not available." }) : Results.Ok(demo);
        })
        .AllowAnonymous()
        .WithName("GetPublicLanguageDemo")
        .WithTags(ApiTags.PublicDemo);

        return app;
    }
}

