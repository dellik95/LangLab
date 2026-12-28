using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Domain.Enums;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class AdminCourseEndpoints : IEndpoint
{
    public const string AdminCoursesRoute = "/api/admin/courses";
    public const string AdminCourseByIdRoute = "/api/admin/courses/{id:guid}";
    public const string AdminCourseStatusRoute = "/api/admin/courses/{id:guid}/status";
    public const string QueryHttpMethod = "QUERY";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminCourseEndpoints(app);

    private static IEndpointRouteBuilder MapAdminCourseEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(AdminCoursesRoute, async (
            string? q,
            string? language,
            string? level,
            string? program,
            PublicationStatus? status,
            int? page,
            int? pageSize,
            SearchAdminCoursesQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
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
            SearchAdminCoursesQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(query, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("QueryAdminCourses")
        .WithTags(ApiTags.AdminCourses)
        .Produces<PagedCoursesResponse>(StatusCodes.Status200OK);

        app.MapGet(AdminCourseByIdRoute, async (
            Guid id,
            GetAdminCourseQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminCourseById")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(AdminCoursesRoute, async (
            CreateCourseRequest request,
            CreateAdminCourseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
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
            UpdateAdminCourseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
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
            ChangeAdminCourseStatusCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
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

