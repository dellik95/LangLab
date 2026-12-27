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
    private static void MapDictionary(IEndpointRouteBuilder app)
    {
        // --- Personal Dictionary (#34 [V01]) ---

        app.MapGet(MyWordsRoute, async (
            string? language,
            string? q,
            string? topic,
            string? level,
            string? status,
            bool? favoritesOnly,
            Guid? deckId,
            bool? unassignedOnly,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetDictionaryQueryHandler handler,
            IUserSessionAccessor session,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var response = await handler.HandleAsync(
                userId,
                context.ActiveTargetLanguage,
                session.Current.UiLocale,
                q,
                topic,
                level,
                status,
                favoritesOnly ?? false,
                deckId,
                unassignedOnly ?? false,
                ct);
            return Results.Ok(response);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyDictionary")
        .WithTags(ApiTags.Vocabulary)
        .Produces<DictionaryResponseDto>(StatusCodes.Status200OK);

        app.MapPost(MyWordsRoute, async (
            SaveUserWordRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            SaveWordCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, request.TargetLanguage, ct);
            var locale = session.Current.UiLocale;
            var outcome = await handler.HandleAsync(userId, request, context.ActiveTargetLanguage, locale, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/me/words/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SaveUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces<UserWordDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(ImportStarterWordsRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            ImportStarterPackCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var locale = session.Current.UiLocale;
            var added = await handler.HandleAsync(userId, context.ActiveTargetLanguage, locale, limit: 10, ct);
            return Results.Ok(new { added });
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("ImportStarterWords")
        .WithTags(ApiTags.Vocabulary);

        app.MapPatch(MyWordByIdRoute, async (
            Guid id,
            PatchUserWordRequest request,
            ICurrentUser currentUser,
            PatchWordCommandHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, id, request, ct, session.Current.UiLocale);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("PatchUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces<UserWordDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(MyWordByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            DeleteWordCommandHandler handler,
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
        .WithName("DeleteUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

