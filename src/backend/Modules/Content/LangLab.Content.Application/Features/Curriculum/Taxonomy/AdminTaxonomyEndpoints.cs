using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Content.Application.Features.Curriculum.Taxonomy;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class AdminTaxonomyEndpoints : IEndpoint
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

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminTaxonomyEndpoints(app);

    private static IEndpointRouteBuilder MapAdminTaxonomyEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(PublicTaxonomyRoute, async (
            string? category,
            string? tag,
            string? locale,
            ListCategoriesQueryHandler listCategoriesQuery,
            ListTagsQueryHandler listTagsQuery,
            SearchCoursesQueryHandler searchCoursesQuery,
            CancellationToken ct) =>
        {
            var categories = await listCategoriesQuery.HandleAsync(ct);
            var tags = await listTagsQuery.HandleAsync(ct);
            var courses = await searchCoursesQuery.HandleAsync(category, tag, locale, publishedOnly: true, ct);
            return Results.Ok(new { categories, tags, courses });
        })
        .AllowAnonymous()
        .WithName("GetPublicTaxonomyCatalog")
        .WithTags(ApiTags.Catalog);

        app.MapGet(CategoriesRoute, async (ListCategoriesQueryHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(CategoriesRoute, async (
            CreateCategoryRequest request,
            CreateCategoryCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{CategoriesRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(CategoryByIdRoute, async (
            Guid id,
            DeleteCategoryCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TagsRoute, async (ListTagsQueryHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(TagsRoute, async (
            CreateTagRequest request,
            CreateTagCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{TagsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(TagByIdRoute, async (
            Guid id,
            DeleteTagCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(AssignTagRoute, async (
            AssignTagRequest request,
            AssignTagCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(AssignTagRoute, async (
            string entityType,
            Guid entityId,
            Guid tagId,
            RemoveTagAssignmentCommandHandler handler,
            CancellationToken ct) =>
        {
            var remaining = await handler.HandleAsync(new AssignTagRequest(entityType, entityId, tagId), ct);
            return Results.Ok(remaining);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(AssignCourseCategoryRoute, async (
            AssignCourseCategoryRequest request,
            AssignCourseCategoryCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TaxonomyCoursesRoute, async (
            string? category,
            string? tag,
            string? locale,
            SearchCoursesQueryHandler handler,
            CancellationToken ct) =>
        {
            var courses = await handler.HandleAsync(category, tag, locale, publishedOnly: false, ct);
            return Results.Ok(courses);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(TranslationsRoute, async (
            Guid? courseId,
            string? locale,
            GetTranslationsQueryHandler handler,
            CancellationToken ct) =>
        {
            var rows = await handler.HandleAsync(courseId, locale ?? "en", ct);
            return Results.Ok(rows);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(TranslationsRoute, async (
            UpsertTranslationRequest request,
            UpsertTranslationCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}

