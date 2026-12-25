using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Domain.Enums;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class AdminExerciseEndpoints : IEndpoint
{
    public const string ExercisesRoute = "/api/admin/exercises";
    public const string ExerciseByIdRoute = "/api/admin/exercises/{id:guid}";
    public const string LessonExercisesRoute = "/api/admin/lessons/{id:guid}/exercises";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminExerciseEndpoints(app);

    private static IEndpointRouteBuilder MapAdminExerciseEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(ExercisesRoute, async (
            string? q,
            string? language,
            string? level,
            ExerciseType? type,
            PublicationStatus? status,
            int? page,
            int? pageSize,
            SearchAdminExercisesQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
                new AdminExerciseSearchQuery(q, language, level, type, status, page ?? 1, pageSize ?? 20),
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("SearchAdminExercises")
        .WithTags(ApiTags.AdminExercises)
        .Produces<PagedAdminExercisesResponse>(StatusCodes.Status200OK);

        app.MapGet(ExerciseByIdRoute, async (
            Guid id,
            GetAdminExerciseQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminExerciseById")
        .WithTags(ApiTags.AdminExercises)
        .Produces<AdminExerciseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(ExercisesRoute, async (
            CreateAdminExerciseRequest request,
            CreateAdminExerciseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/admin/exercises/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateAdminExercise")
        .WithTags(ApiTags.AdminExercises)
        .Produces<AdminExerciseDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPut(ExerciseByIdRoute, async (
            Guid id,
            UpdateAdminExerciseRequest request,
            UpdateAdminExerciseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminExercise")
        .WithTags(ApiTags.AdminExercises)
        .Produces<AdminExerciseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(LessonExercisesRoute, async (
            Guid id,
            ReplaceLessonExercisesRequest request,
            ReplaceLessonExercisesCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ReplaceLessonExercises")
        .WithTags(ApiTags.AdminExercises)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}

