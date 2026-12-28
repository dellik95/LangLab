using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;
using LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Learning.Vocabulary;

public sealed partial class VocabularyEndpoints
{
    private static void MapReviews(IEndpointRouteBuilder app)
    {
        // --- FSRS-5 Reviews (#35 [V02]) ---

        app.MapGet(DueReviewsRoute, async (
            string? language,
            int? limit,
            Guid? deckId,
            bool? practiceAll,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetDueReviewsQueryHandler handler,
            IUserSessionAccessor session,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var queue = await handler.HandleAsync(
                userId,
                context.ActiveTargetLanguage,
                session.Current.UiLocale,
                limit,
                deckId,
                practiceAll ?? false,
                ct);
            return Results.Ok(queue);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("GetDueReviews")
        .WithTags(ApiTags.Vocabulary)
        .Produces<DueReviewsQueueDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(RateReviewRoute, async (
            Guid id,
            RateReviewCardRequest request,
            ICurrentUser currentUser,
            RateCardCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("RateReviewCard")
        .WithTags(ApiTags.Vocabulary)
        .Produces<RateReviewCardResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(CompleteReviewSessionRoute, async (
            CompleteSrsSessionRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            CompleteSrsSessionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyGoalPoints);
            var result = await handler.HandleAsync(userId, request, prefs, ct);
            return result.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("CompleteSrsReviewSession")
        .WithTags(ApiTags.Vocabulary)
        .Produces<CompleteSrsSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

