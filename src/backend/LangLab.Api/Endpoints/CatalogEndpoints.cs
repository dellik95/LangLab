using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class CatalogEndpoints
{
    public const string CoursesRoute = "/api/courses";
    public const string CourseBySlugRoute = "/api/courses/{slug}";
    public const string LessonByIdRoute = "/api/lessons/{id:guid}";

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(CoursesRoute, async (
            string? q,
            string? language,
            string? instructionLocale,
            string? level,
            int? page,
            int? pageSize,
            PublicCatalogHandler handler,
            CancellationToken ct) =>
        {
            var response = await handler.SearchAsync(
                new CatalogCoursesQuery(
                    q,
                    language,
                    instructionLocale,
                    level,
                    page ?? ContentPaginationDefaults.DefaultPage,
                    pageSize ?? ContentPaginationDefaults.DefaultPageSize),
                ct);
            return Results.Ok(response);
        })
        .AllowAnonymous()
        .WithName("GetPublicCourses")
        .WithTags(ApiTags.Catalog)
        .Produces<PagedPublicCatalogResponse>(StatusCodes.Status200OK);

        app.MapMethods(CoursesRoute, [AdminCourseEndpoints.QueryHttpMethod], async (
            CatalogCoursesQuery query,
            PublicCatalogHandler handler,
            CancellationToken ct) =>
        {
            var response = await handler.SearchAsync(query, ct);
            return Results.Ok(response);
        })
        .AllowAnonymous()
        .WithName("QueryPublicCourses")
        .WithTags(ApiTags.Catalog)
        .Produces<PagedPublicCatalogResponse>(StatusCodes.Status200OK);

        app.MapGet(CourseBySlugRoute, async (
            string slug,
            PublicCatalogHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetBySlugAsync(slug, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("GetPublicCourseBySlug")
        .WithTags(ApiTags.Catalog)
        .Produces<PublicCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LessonByIdRoute, async (
            Guid id,
            LessonPlayerHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetPublishedLessonAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetPublishedLessonById")
        .WithTags(ApiTags.Catalog)
        .Produces<PublishedLessonDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
