using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Taxonomy;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminTaxonomyEndpoints
{
    public const string CategoriesRoute = "/api/admin/content/categories";
    public const string CategoryByIdRoute = "/api/admin/content/categories/{id:guid}";
    public const string TagsRoute = "/api/admin/content/tags";
    public const string TagByIdRoute = "/api/admin/content/tags/{id:guid}";
    public const string AssignTagRoute = "/api/admin/content/tags/assign";
    public const string AssignCourseCategoryRoute = "/api/admin/content/courses/category";
    public const string TranslationsRoute = "/api/admin/content/translations";
    public const string TaxonomyCoursesRoute = "/api/admin/content/taxonomy-courses";
    public const string PublicTaxonomyRoute = "/api/courses/taxonomy";

    public static IEndpointRouteBuilder MapAdminTaxonomyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(PublicTaxonomyRoute, async (
            string? category,
            string? tag,
            string? locale,
            TaxonomyLocalizationHandler handler,
            CancellationToken ct) =>
        {
            var categories = await handler.ListCategoriesAsync(ct);
            var tags = await handler.ListTagsAsync(ct);
            var courses = await handler.SearchCoursesAsync(category, tag, locale, publishedOnly: true, ct);
            return Results.Ok(new { categories, tags, courses });
        })
        .AllowAnonymous()
        .WithName("GetPublicTaxonomyCatalog")
        .WithTags(ApiTags.Catalog);

        app.MapGet(CategoriesRoute, async (TaxonomyLocalizationHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.ListCategoriesAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(CategoriesRoute, async (
            CreateCategoryRequest request,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CreateCategoryAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{CategoriesRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(CategoryByIdRoute, async (
            Guid id,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteCategoryAsync(id, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TagsRoute, async (TaxonomyLocalizationHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.ListTagsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(TagsRoute, async (
            CreateTagRequest request,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CreateTagAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TagsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(TagByIdRoute, async (
            Guid id,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteTagAsync(id, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(AssignTagRoute, async (
            AssignTagRequest request,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.AssignTagAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(AssignTagRoute, async (
            string entityType,
            Guid entityId,
            Guid tagId,
            TaxonomyLocalizationHandler handler,
            CancellationToken ct) =>
        {
            var remaining = await handler.RemoveTagAssignmentAsync(new AssignTagRequest(entityType, entityId, tagId), ct);
            return Results.Ok(remaining);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(AssignCourseCategoryRoute, async (
            AssignCourseCategoryRequest request,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.AssignCourseCategoryAsync(request, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TaxonomyCoursesRoute, async (
            string? category,
            string? tag,
            string? locale,
            TaxonomyLocalizationHandler handler,
            CancellationToken ct) =>
        {
            var courses = await handler.SearchCoursesAsync(category, tag, locale, publishedOnly: false, ct);
            return Results.Ok(courses);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TranslationsRoute, async (
            Guid? courseId,
            string? locale,
            TaxonomyLocalizationHandler handler,
            CancellationToken ct) =>
        {
            var rows = await handler.GetTranslationsAsync(courseId, locale ?? "en", ct);
            return Results.Ok(rows);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(TranslationsRoute, async (
            UpsertTranslationRequest request,
            TaxonomyLocalizationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UpsertTranslationAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}
