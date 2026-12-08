using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class TranslationAdministration
{
    public static void MapTranslationAdministration(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/ai/translations").RequireAuthorization(AuthorizationPolicies.AdminOnly).WithTags(ApiTags.AdminAi);
        group.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            http.Response.Headers.CacheControl = "private, no-store";
            if (!HttpMethods.IsGet(http.Request.Method) && http.Request.Path != "/api/admin/ai/translations/search")
            {
                var audit = http.RequestServices.GetRequiredService<IIdentityOperations>();
                await audit.AuditTranslationAsync(http.GetRequiredUserId(), http.Request.Method, http.Request.Path.Value,
                    ApiOutcomeMapper.ResolveTraceId(http), http.RequestAborted);
            }
            return await next(ctx);
        });

        group.MapGet("/providers", (TranslationAdministrationHandler handler, CancellationToken ct) => handler.GetProvidersAsync(ct));
        group.MapPut("/providers/{name}", async (string name, TranslationProviderConfiguration input, TranslationAdministrationHandler handler,
            HttpContext http, CancellationToken ct) => (await handler.SetProviderAsync(name, input, ct)).ToHttpResult(http, Results.NoContent));
        group.MapPost("/providers/{name}/test", async (string name, HttpContext http, ContextualTranslatorHandler handler, CancellationToken ct) =>
        {
            var request = new TranslateTextRequest("en", "es", "Good morning", "A1", "", "en", Guid.NewGuid().ToString("N"));
            var result = await handler.GenerateAsync(http.GetRequiredUserId(), request, ApiOutcomeMapper.ResolveTraceId(http), name, ct);
            return result.ToHttpResult(http, _ => Results.Ok(new { connected = true }));
        });
        group.MapGet("/usage", (ITranslationAdministrationStore store, CancellationToken ct) => store.GetUsageAsync(ct));
        group.MapPost("/search", (TranslationSearch search, ITranslationAdministrationStore store, CancellationToken ct) => store.SearchAsync(search, ct));
        group.MapPost("/standard", async (StandardTranslation input, TranslationAdministrationHandler handler, HttpContext http, CancellationToken ct) =>
            (await handler.CreateStandardAsync(input, ApiOutcomeMapper.ResolveTraceId(http), ct)).ToHttpResult(http, id => Results.Ok(new { id })));
        group.MapGet("/{id:guid}/history", async (Guid id, ITranslationAdministrationStore store, CancellationToken ct) =>
            await store.GetHistoryAsync(id, ct) is { } history ? Results.Content(history, "application/json") : Results.NotFound());
        group.MapPost("/{id:guid}/{action}", async (Guid id, string action, TranslationChange change, TranslationAdministrationHandler handler, HttpContext http, CancellationToken ct) =>
            (await handler.ChangeAsync(id, action, change, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct)).ToHttpResult(http, Results.NoContent));
    }
}
