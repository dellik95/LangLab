using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Api.Endpoints;

public static partial class VocabularyEndpoints
{
    private static void MapLearningPath(IEndpointRouteBuilder app)
    {
        // --- Learning Path & Enrollments (#21 [L02]) ---

        app.MapPost(EnrollmentsRoute, async (
            EnrollCourseRequest request,
            ICurrentUser currentUser,
            EnrollInCourseCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, request.CourseId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("EnrollInCourse")
        .WithTags(ApiTags.LearningPath)
        .Produces<CourseEnrollmentDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LearningPathRoute, async (
            string? language,
            string? courseSlug,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetLearningPathQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var dto = await handler.HandleAsync(userId, context.ActiveTargetLanguage, courseSlug, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyLearningPath")
        .WithTags(ApiTags.LearningPath)
        .Produces<LearningPathDto>(StatusCodes.Status200OK);

        app.MapGet(CoursePathRoute, async (
            Guid id,
            ICurrentUser currentUser,
            GetCoursePathQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyCoursePath")
        .WithTags(ApiTags.LearningPath)
        .Produces<LearningPathDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
