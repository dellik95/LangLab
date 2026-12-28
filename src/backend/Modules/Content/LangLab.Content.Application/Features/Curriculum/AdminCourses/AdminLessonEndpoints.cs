using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class AdminLessonEndpoints : IEndpoint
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

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminLessonEndpoints(app);

    private static IEndpointRouteBuilder MapAdminLessonEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(ModuleLessonsRoute, async (
            Guid moduleId,
            CreateLessonRequest request,
            CreateAdminLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(moduleId, request, ct);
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
            UpdateAdminLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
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
            DeleteAdminLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LessonPreviewRoute, async (
            Guid id,
            GetAdminLessonPreviewQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("PreviewAdminLesson")
        .WithTags(ApiTags.AdminCourses)
        .Produces<AdminLessonPreviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // CMS: Reorder, Move (cross-language blocked), Block Editor, Revisions & Review Workflow
        app.MapPut(ModuleLessonsReorderRoute, async (
            Guid moduleId,
            ReorderLessonsRequest request,
            ReorderLessonsCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(moduleId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ReorderAdminModuleLessons")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonMoveRoute, async (
            Guid id,
            MoveLessonRequest request,
            MoveLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("MoveAdminLesson")
        .WithTags(ApiTags.AdminCourses);

        app.MapGet(LessonByIdRoute, async (
            Guid id,
            GetLessonDetailQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminLessonDetail")
        .WithTags(ApiTags.AdminCourses);

        app.MapPut(LessonBlocksRoute, async (
            Guid id,
            SaveLessonBlocksRequest request,
            ICurrentUser currentUser,
            SaveBlocksCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, request, actorId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("SaveAdminLessonBlocks")
        .WithTags(ApiTags.AdminCourses);

        app.MapGet(LessonRevisionsRoute, async (
            Guid id,
            GetLessonRevisionsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminLessonRevisions")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonRestoreRevisionRoute, async (
            Guid id,
            int? expectedVersion,
            Guid revisionId,
            ICurrentUser currentUser,
            RestoreLessonRevisionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, revisionId, actorId, ct, expectedVersion);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("RestoreAdminLessonRevision")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonSubmitReviewRoute, async (
            Guid id,
            int? expectedVersion,
            ICurrentUser currentUser,
            SubmitForReviewCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, actorId, ct, expectedVersion);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("SubmitAdminLessonForReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonApproveReviewRoute, async (
            Guid id,
            ReviewDecisionRequest? request,
            ICurrentUser currentUser,
            ApproveReviewCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } reviewerId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, request ?? new ReviewDecisionRequest(null), reviewerId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentReview)
        .WithName("ApproveAdminLessonReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonRejectReviewRoute, async (
            Guid id,
            ReviewDecisionRequest request,
            ICurrentUser currentUser,
            RejectReviewCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } reviewerId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, request, reviewerId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentReview)
        .WithName("RejectAdminLessonReview")
        .WithTags(ApiTags.AdminCourses);

        app.MapPost(LessonPublishCmsRoute, async (
            Guid id,
            int? expectedVersion,
            ICurrentUser currentUser,
            PublishLessonCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } publisherId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, publisherId, ct, expectedVersion);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentPublish)
        .WithName("PublishAdminLessonCms")
        .WithTags(ApiTags.AdminCourses);

        return app;
    }
}

