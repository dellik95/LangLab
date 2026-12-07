using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Domain.Enums;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminCourseEndpoints
{
    public const string AdminCoursesRoute = "/api/admin/courses";
    public const string AdminCourseByIdRoute = "/api/admin/courses/{id:guid}";
    public const string AdminCourseStatusRoute = "/api/admin/courses/{id:guid}/status";
    public const string QueryHttpMethod = "QUERY";

    public static IEndpointRouteBuilder MapAdminCourseEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(AdminCoursesRoute, async (
            string? q,
            string? language,
            string? level,
            string? program,
            PublicationStatus? status,
            int? page,
            int? pageSize,
            AdminCoursesHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.SearchAsync(
                new AdminCoursesQuery(
                    q,
                    language,
                    level,
                    status,
                    page ?? ContentPaginationDefaults.DefaultPage,
                    pageSize ?? ContentPaginationDefaults.DefaultPageSize,
                    program),
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminCourses")
        .WithTags(ApiTags.AdminCourses)
        .Produces<PagedCoursesResponse>(StatusCodes.Status200OK);

        app.MapMethods(AdminCoursesRoute, [QueryHttpMethod], async (
            AdminCoursesQuery query,
            AdminCoursesHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.SearchAsync(query, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("QueryAdminCourses")
        .WithTags(ApiTags.AdminCourses)
        .Produces<PagedCoursesResponse>(StatusCodes.Status200OK);

        app.MapGet(AdminCourseByIdRoute, async (
            Guid id,
            AdminCoursesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetByIdAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminCourseById")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(AdminCoursesRoute, async (
            CreateCourseRequest request,
            AdminCoursesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CreateAsync(request, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"{AdminCoursesRoute}/{created.Id}", created));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateAdminCourse")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminCourseDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(AdminCourseByIdRoute, async (
            Guid id,
            UpdateCourseRequest request,
            AdminCoursesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UpdateAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminCourse")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPatch(AdminCourseStatusRoute, async (
            Guid id,
            ChangeCourseStatusRequest request,
            AdminCoursesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ChangeStatusAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ChangeAdminCourseStatus")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
