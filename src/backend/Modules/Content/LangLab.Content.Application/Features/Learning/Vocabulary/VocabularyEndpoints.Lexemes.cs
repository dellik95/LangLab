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
    private static void MapLexemes(IEndpointRouteBuilder app)
    {
        app.MapGet(LessonVocabularyRoute, async (
            Guid id,
            ICurrentUser currentUser,
            GetLessonVocabularyQueryHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var locale = session.Current.UiLocale;
            var outcome = await handler.HandleAsync(id, currentUser.UserId, locale, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetLessonVocabulary")
        .WithTags(ApiTags.Vocabulary)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(CuratedLexemesRoute, async (
            string? language,
            string? q,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetCuratedLexemesQueryHandler handler,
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
            var list = await handler.HandleAsync(userId, context.ActiveTargetLanguage, locale, q, ct);
            return Results.Ok(list);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetCuratedLexemes")
        .WithTags(ApiTags.Vocabulary)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK);

        // --- Tap-to-Translate & Save Instant Lexeme Lookup (#122 [UX01]) ---

        app.MapPost(LexemeLookupRoute, async (
            LookupRequest request,
            ICurrentUser currentUser,
            LexemeLookupHandler handler,
            IUserSessionAccessor session,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            httpContext.Response.Headers.CacheControl = "private, no-store";
            var outcome = await handler.HandleAsync(userId, request, session.Current.UiLocale, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            if (outcome.Value is DomainFailure { Value: ValidationFailure { Code: LookupRequest.InvalidTermCode } invalid })
                return Results.BadRequest(new { error = invalid.Message });

            return outcome.ToHttpResult(httpContext, dto => Results.Ok(dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.VocabTapTranslate)
        .WithName("LookupLexeme")
        .WithTags(ApiTags.Vocabulary)
        .Produces<LexemeLookupDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

