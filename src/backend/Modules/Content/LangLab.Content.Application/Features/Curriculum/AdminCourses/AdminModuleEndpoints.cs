using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class AdminModuleEndpoints : IEndpoint
{
    public const string CourseModulesRoute = "/api/admin/courses/{courseId:guid}/modules";
    public const string CourseModulesReorderRoute = "/api/admin/courses/{courseId:guid}/modules/reorder";
    public const string ModuleByIdRoute = "/api/admin/modules/{id:guid}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminModuleEndpoints(app);

    private static IEndpointRouteBuilder MapAdminModuleEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(CourseModulesRoute, async (
            Guid courseId,
            CreateModuleRequest request,
            CreateAdminModuleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(courseId, request, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/modules/{created.Id}", created));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateAdminModule")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminModuleDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPut(ModuleByIdRoute, async (
            Guid id,
            UpdateModuleRequest request,
            UpdateAdminModuleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminModule")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminModuleDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(CourseModulesReorderRoute, async (
            Guid courseId,
            ReorderModulesRequest request,
            ReorderAdminModuleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(courseId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ReorderAdminModules")
        .WithTags(ApiTags.AdminCourses)
        .Produces<IReadOnlyList<AdminModuleDetailDto>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(ModuleByIdRoute, async (
            Guid id,
            DeleteAdminModuleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteAdminModule")
        .WithTags(ApiTags.AdminCourses)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}

