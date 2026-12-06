using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminLessonEndpoints
{
    public const string ModuleLessonsRoute = "/api/admin/modules/{moduleId:guid}/lessons";
    public const string ModuleLessonsReorderRoute = "/api/admin/modules/{moduleId:guid}/lessons/reorder";
    public const string LessonByIdRoute = "/api/admin/lessons/{id:guid}";
    public const string LessonMoveRoute = "/api/admin/lessons/{id:guid}/move";
    public const string LessonBlocksRoute = "/api/admin/lessons/{id:guid}/blocks";
    public const string LessonRevisionsRoute = "/api/admin/lessons/{id:guid}/revisions";
    public const string LessonRestoreRevisionRoute = "/api/admin/lessons/{id:guid}/revisions/{revisionId:guid}/restore";
    public const string LessonSubmitReviewRoute = "/api/admin/lessons/{id:guid}/submit-review";
    public const string LessonApproveReviewRoute = "/api/admin/lessons/{id:guid}/approve";
    public const string LessonRejectReviewRoute = "/api/admin/lessons/{id:guid}/reject";
    public const string LessonPublishCmsRoute = "/api/admin/lessons/{id:guid}/publish";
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

        // Wave 8 CMS: Reorder, Move (cross-language blocked), Block Editor, Revisions & Review Workflow
        app.MapPut(ModuleLessonsReorderRoute, async (
            Guid moduleId,
            ReorderLessonsRequest request,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ReorderLessonsAsync(moduleId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ReorderAdminModuleLessons")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonMoveRoute, async (
            Guid id,
            MoveLessonRequest request,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.MoveLessonAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("MoveAdminLesson")
        .WithTags(ApiTags.AdminCourses);

        app.MapGet(LessonByIdRoute, async (
            Guid id,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetLessonDetailAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminLessonDetail")
        .WithTags(ApiTags.AdminCourses);

        app.MapPut(LessonBlocksRoute, async (
            Guid id,
            SaveLessonBlocksRequest request,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.SaveBlocksAsync(id, request, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("SaveAdminLessonBlocks")
        .WithTags(ApiTags.AdminCourses);

        app.MapGet(LessonRevisionsRoute, async (
            Guid id,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetRevisionsAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminLessonRevisions")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonRestoreRevisionRoute, async (
            Guid id,
            Guid revisionId,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.RestoreRevisionAsync(id, revisionId, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("RestoreAdminLessonRevision")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonSubmitReviewRoute, async (
            Guid id,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.SubmitForReviewAsync(id, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("SubmitAdminLessonForReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonApproveReviewRoute, async (
            Guid id,
            ReviewDecisionRequest? request,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } reviewerId) return Results.Unauthorized();
            var outcome = await handler.ApproveReviewAsync(id, request ?? new ReviewDecisionRequest(null), reviewerId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentReview)
        .WithName("ApproveAdminLessonReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonRejectReviewRoute, async (
            Guid id,
            ReviewDecisionRequest request,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } reviewerId) return Results.Unauthorized();
            var outcome = await handler.RejectReviewAsync(id, request, reviewerId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentReview)
        .WithName("RejectAdminLessonReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonPublishCmsRoute, async (
            Guid id,
            ICurrentUser currentUser,
            LessonCmsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } publisherId) return Results.Unauthorized();
            var outcome = await handler.PublishLessonAsync(id, publisherId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentPublish)
        .WithName("PublishAdminLessonCms")
        .WithTags(ApiTags.AdminCourses);

        return app;
    }
}
