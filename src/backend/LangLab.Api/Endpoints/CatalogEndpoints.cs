using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.AdminCourses;
using LangLab.Content.Application.Catalog;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class CatalogEndpoints
{
    public const string CoursesRoute = "/api/courses";
    public const string CourseBySlugRoute = "/api/courses/{slug}";
    public const string CourseProgressRoute = "/api/courses/{slug}/progress";
    public const string LessonByIdRoute = "/api/lessons/{id:guid}";
    public const string LessonProgressRoute = "/api/lessons/{id:guid}/progress";

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(CoursesRoute, async (
            string? q,
            string? language,
            string? instructionLocale,
            string? level,
            string? program,
            int? page,
            int? pageSize,
            SearchCatalogCoursesQueryHandler handler,
            CancellationToken ct) =>
        {
            var response = await handler.HandleAsync(
                new CatalogCoursesQuery(
                    q,
                    language,
                    instructionLocale,
                    level,
                    page ?? ContentPaginationDefaults.DefaultPage,
                    pageSize ?? ContentPaginationDefaults.DefaultPageSize,
                    program),
                ct);
            return Results.Ok(response);
        })
        .AllowAnonymous()
        .WithName("GetPublicCourses")
        .WithTags(ApiTags.Catalog)
        .Produces<PagedPublicCatalogResponse>(StatusCodes.Status200OK);

        app.MapMethods(CoursesRoute, [AdminCourseEndpoints.QueryHttpMethod], async (
            CatalogCoursesQuery query,
            SearchCatalogCoursesQueryHandler handler,
            CancellationToken ct) =>
        {
            var response = await handler.HandleAsync(query, ct);
            return Results.Ok(response);
        })
        .AllowAnonymous()
        .WithName("QueryPublicCourses")
        .WithTags(ApiTags.Catalog)
        .Produces<PagedPublicCatalogResponse>(StatusCodes.Status200OK);

        app.MapGet(CourseBySlugRoute, async (
            string slug,
            GetCatalogCourseBySlugQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(slug, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("GetPublicCourseBySlug")
        .WithTags(ApiTags.Catalog)
        .Produces<PublicCourseDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(CourseProgressRoute, async (
            string slug,
            ICurrentUser currentUser,
            GetCourseProgressQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, slug, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyCourseProgress")
        .WithTags(ApiTags.Catalog)
        .Produces<CourseProgressSummaryDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LessonByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            GetPublishedLessonQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, currentUser.UserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetPublishedLessonById")
        .WithTags(ApiTags.Catalog)
        .Produces<PublishedLessonDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPut(LessonProgressRoute, async (
            Guid id,
            SaveLessonProgressRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            SaveProgressCommandHandler handler,
            CompleteLessonCommandHandler progressHandler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request, ct);
            if (outcome.Value is LessonProgressDto saved &&
                (saved.IsCompleted || request.IsCompleted || request.ProgressPercent >= ContentLimits.MaxProgressPercent))
            {
                var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
                var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
                await progressHandler.HandleAsync(
                    userId,
                    id,
                    new CompleteLessonRequest(LastSectionId: request.LastSectionId, StateJson: request.StateJson),
                    prefs,
                    ct);
            }

            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SaveMyLessonProgress")
        .WithTags(ApiTags.Catalog)
        .Produces<LessonProgressDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
