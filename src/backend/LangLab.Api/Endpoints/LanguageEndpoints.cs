using LangLab.Api.Constants;
using LangLab.Content.Contracts;

namespace LangLab.Api.Endpoints;

public static class LanguageEndpoints
{
    public const string LanguagesRoute = "/api/languages";

    public static IEndpointRouteBuilder MapLanguageEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LanguagesRoute, async (ILanguageRegistryReader reader, CancellationToken ct) =>
        {
            var languages = await reader.GetActiveLanguagesAsync(ct);
            return Results.Ok(languages);
        })
        .WithName("GetActiveLanguages")
        .WithTags(ApiTags.Languages)
        .Produces<IReadOnlyList<LanguageProfileDto>>(StatusCodes.Status200OK);

        return app;
    }
}
