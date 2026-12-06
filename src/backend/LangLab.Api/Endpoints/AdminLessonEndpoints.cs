using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.AdminCourses;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminLessonEndpoints
{
    public const string ModuleLessonsRoute = "/api/admin/modules/{moduleId:guid}/lessons";
    public const string LessonByIdRoute = "/api/admin/lessons/{id:guid}";
    public const string LessonPreviewRoute = "/api/admin/lessons/{id:guid}/preview";

    public static IEndpointRouteBuilder MapAdminLessonEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(ModuleLessonsRoute, async (
            Guid moduleId,
            CreateLessonRequest request,
            AdminLessonsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CreateAsync(moduleId, request, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/lessons/{created.Id}", created));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminLessonDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(LessonByIdRoute, async (
            Guid id,
            UpdateLessonRequest request,
            AdminLessonsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UpdateAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminLessonDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapDelete(LessonByIdRoute, async (
            Guid id,
            AdminLessonsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LessonPreviewRoute, async (
            Guid id,
            AdminLessonsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetPreviewAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("PreviewAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminLessonPreviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
