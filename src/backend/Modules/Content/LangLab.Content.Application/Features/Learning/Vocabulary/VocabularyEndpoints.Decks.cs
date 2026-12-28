using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Application.Features.Learning.Vocabulary.Decks;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Content.Application.Features.Learning.Vocabulary;

public sealed partial class VocabularyEndpoints
{
    public const string MyDecksRoute = "/api/me/vocabulary-decks";
    public const string MyDeckByIdRoute = "/api/me/vocabulary-decks/{id:guid}";
    public const string MyDeckWordsRoute = "/api/me/vocabulary-decks/{id:guid}/words";
    public const string MyDeckWordByIdRoute = "/api/me/vocabulary-decks/{id:guid}/words/{wordId:guid}";
    public const string AutoOrganizeDecksRoute = "/api/me/vocabulary-decks/auto-organize";

    private static void MapDecks(IEndpointRouteBuilder app)
    {
        app.MapGet(MyDecksRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetDecksQueryHandler handler,
            IUserSessionAccessor session,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var response = await handler.HandleAsync(userId, context.ActiveTargetLanguage, session.Current.UiLocale, ct);
            return Results.Ok(response);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyVocabularyDecks")
        .WithTags(ApiTags.Vocabulary)
        .Produces<VocabularyDecksResponseDto>(StatusCodes.Status200OK);

        app.MapPost(MyDecksRoute, async (
            CreateVocabularyDeckRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            CreateDeckCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, request.TargetLanguage, ct);
            var outcome = await handler.HandleAsync(userId, request, context.ActiveTargetLanguage, session.Current.UiLocale, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/me/vocabulary-decks/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CreateVocabularyDeck")
        .WithTags(ApiTags.Vocabulary)
        .Produces<VocabularyDeckDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPatch(MyDeckByIdRoute, async (
            Guid id,
            UpdateVocabularyDeckRequest request,
            ICurrentUser currentUser,
            UpdateDeckCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request, session.Current.UiLocale, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("UpdateVocabularyDeck")
        .WithTags(ApiTags.Vocabulary)
        .Produces<VocabularyDeckDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(MyDeckByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            DeleteDeckCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("DeleteVocabularyDeck")
        .WithTags(ApiTags.Vocabulary)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(MyDeckWordsRoute, async (
            Guid id,
            ManageDeckWordsRequest request,
            ICurrentUser currentUser,
            AddWordsToDeckCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request.WordIds ?? [], session.Current.UiLocale, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("AddWordsToVocabularyDeck")
        .WithTags(ApiTags.Vocabulary)
        .Produces<VocabularyDeckDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(MyDeckWordByIdRoute, async (
            Guid id,
            Guid wordId,
            ICurrentUser currentUser,
            RemoveWordFromDeckCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, wordId, session.Current.UiLocale, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("RemoveWordFromVocabularyDeck")
        .WithTags(ApiTags.Vocabulary)
        .Produces<VocabularyDeckDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(AutoOrganizeDecksRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            AutoOrganizeDecksCommandHandler handler,
            IUserSessionAccessor session,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var response = await handler.HandleAsync(userId, context.ActiveTargetLanguage, session.Current.UiLocale, ct);
            return Results.Ok(response);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("AutoOrganizeVocabularyDecks")
        .WithTags(ApiTags.Vocabulary)
        .Produces<AutoOrganizeDecksResponseDto>(StatusCodes.Status200OK);
    }
}
