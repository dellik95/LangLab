using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Application.Features.Curriculum.Grammar;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class GrammarEndpoints : IEndpoint
{
    public const string GrammarListRoute = "/api/grammar";
    public const string GrammarDetailRoute = "/api/grammar/{slug}";
    public const string GrammarPracticeRoute = "/api/grammar/{slug}/practice";
    public const string AdminGrammarRoute = "/api/admin/grammar";
    public const string AdminGrammarByIdRoute = "/api/admin/grammar/{id:guid}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapGrammarEndpoints(app);

    private static IEndpointRouteBuilder MapGrammarEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(GrammarListRoute, async (
            string? language,
            string? level,
            string? category,
            string? search,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            ListGrammarTopicsQueryHandler handler,
            CancellationToken ct) =>
        {
            var effectiveLang = language;
            if (string.IsNullOrWhiteSpace(effectiveLang) && currentUser.UserId is { } userId)
            {
                var ctx = await contextReader.GetAsync(userId, null, ct);
                effectiveLang = ctx.ActiveTargetLanguage;
            }

            var items = await handler.HandleAsync(effectiveLang, level, category, search, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("ListGrammarTopics")
        .WithTags(ApiTags.Grammar)
        .Produces<IReadOnlyList<GrammarTopicSummaryDto>>(StatusCodes.Status200OK);

        app.MapGet(GrammarDetailRoute, async (
            string slug,
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetGrammarTopicQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var effectiveLang = language;
            if (string.IsNullOrWhiteSpace(effectiveLang) && currentUser.UserId is { } userId)
            {
                var ctx = await contextReader.GetAsync(userId, null, ct);
                effectiveLang = ctx.ActiveTargetLanguage;
            }

            var outcome = await handler.HandleAsync(effectiveLang, slug, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetGrammarTopic")
        .WithTags(ApiTags.Grammar)
        .Produces<GrammarTopicDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(GrammarPracticeRoute, async (
            string slug,
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            StartTopicPracticeCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var outcome = await handler.HandleAsync(userId, ctx.ActiveTargetLanguage, slug, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/exercise-sessions/{dto.SessionId}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("StartGrammarTopicPractice")
        .WithTags(ApiTags.Grammar)
        .Produces<ExerciseSessionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(AdminGrammarRoute, async (
            CreateGrammarTopicRequest request,
            CreateTopicCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{GrammarListRoute}/{dto.Slug}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminGrammarTopic")
        .WithTags(ApiTags.Grammar)
        .Produces<GrammarTopicDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(AdminGrammarByIdRoute, async (
            Guid id,
            UpdateGrammarTopicRequest request,
            UpdateTopicCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminGrammarTopic")
        .WithTags(ApiTags.Grammar)
        .Produces<GrammarTopicDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(AdminGrammarByIdRoute, async (
            Guid id,
            DeleteTopicCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("DeleteAdminGrammarTopic")
        .WithTags(ApiTags.Grammar)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}

