using LangLab.Translation.Application.Common;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class TranslationAdministrationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(TranslationRoutes.AdminTranslationsPrefix)
            .RequireAuthorization(AuthorizationPolicies.AdminOnly)
            .WithTags(ApiTags.AdminAi);

        group.AddEndpointFilter(async (ctx, next) =>
        {
            var http = ctx.HttpContext;
            http.Response.Headers.CacheControl = "private, no-store";
            if (!HttpMethods.IsGet(http.Request.Method) &&
                http.Request.Path != "/api/admin/ai/translations/search" &&
                http.Request.Path != "/api/admin/ai/translations/route-preview")
            {
                var audit = http.RequestServices.GetRequiredService<IIdentityOperations>();
                await audit.AuditTranslationAsync(http.GetRequiredUserId(), http.Request.Method, http.Request.Path.Value,
                    ApiOutcomeMapper.ResolveTraceId(http), http.RequestAborted);
            }
            return await next(ctx);
        });

        group.MapGet("/options", () => TranslationAdminValidator.Options);
        group.MapGet("/providers", (GetTranslationProvidersQueryHandler handler, CancellationToken ct) => handler.HandleAsync(ct));
        group.MapPut("/providers/{name}", async (string name, TranslationProviderUpdate input, SetTranslationProviderCommandHandler handler,
            HttpContext http, CancellationToken ct) => (await handler.HandleAsync(name, input, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct)).ToHttpResult(http, Results.NoContent));
        group.MapGet("/providers/{name}/history", async (string name, GetTranslationProviderHistoryQueryHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(name, ct) is { } history ? Results.Content(history, "application/json") : Results.NotFound());
        group.MapPost("/providers/{name}/rollback", async (string name, TranslationPolicyRollbackRequest input, RollbackTranslationProviderCommandHandler handler,
            HttpContext http, CancellationToken ct) =>
            (await handler.HandleAsync(name, input, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct)).ToHttpResult(http, Results.NoContent));
        group.MapPost("/route-preview", async (TranslationRoutePreviewRequest input, PreviewTranslationRouteQueryHandler handler,
            HttpContext http, CancellationToken ct) =>
            (await handler.HandleAsync(input, ct)).ToHttpResult(http, Results.Ok));
        group.MapPost("/providers/{name}/test", async (string name, HttpContext http, TranslationGeneration generator, CancellationToken ct) =>
        {
            var request = new TranslateTextRequest("en", "es", "Good morning", InstructionLocale: "en",
                Operation: name == TranslationProviderNames.Ai ? TranslationOperations.Explain : TranslationOperations.Plain);
            var result = await generator.GenerateAsync(http.GetRequiredUserId(), request, ApiOutcomeMapper.ResolveTraceId(http), name, ct);
            return result.ToHttpResult(http, _ => Results.Ok(new { connected = true }));
        });
        group.MapGet("/usage", (GetTranslationUsageQueryHandler handler, CancellationToken ct) => handler.HandleAsync(ct));
        group.MapPost("/search", (TranslationSearch search, SearchTranslationsQueryHandler handler, CancellationToken ct) => handler.HandleAsync(search, ct));
        group.MapPost("/standard", async (StandardTranslation input, CreateStandardTranslationCommandHandler handler, HttpContext http, CancellationToken ct) =>
            (await handler.HandleAsync(input, ApiOutcomeMapper.ResolveTraceId(http), http.GetRequiredUserId(), ct)).ToHttpResult(http, id => Results.Ok(new { id })));
        group.MapGet("/{id:guid}/history", async (Guid id, GetTranslationRevisionHistoryQueryHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(id, ct) is { } history ? Results.Content(history, "application/json") : Results.NotFound());
        group.MapPost("/{id:guid}/{action}", async (Guid id, string action, TranslationChange change,
            EditTranslationCommandHandler edit, RegenerateTranslationCommandHandler regenerate,
            InvalidateTranslationCommandHandler invalidate, TranslationRevisionEditor editor, HttpContext http, CancellationToken ct) =>
        {
            var result = action switch
            {
                "edit" => await edit.HandleAsync(id, change, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct),
                "regenerate" => await regenerate.HandleAsync(id, change, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct),
                "invalidate" => await invalidate.HandleAsync(id, change.Revision, http.GetRequiredUserId(), ApiOutcomeMapper.ResolveTraceId(http), ct),
                _ => await editor.RejectUnsupportedActionAsync(id, change.Revision, ct)
            };
            return result.ToHttpResult(http, Results.NoContent);
        });
    }
}
