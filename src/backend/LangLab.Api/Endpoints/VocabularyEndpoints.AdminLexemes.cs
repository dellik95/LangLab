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
    private static void MapAdminLexemes(IEndpointRouteBuilder app)
    {
        // --- Admin Lexeme Management (#113 [L02a]) ---

        app.MapGet(AdminLexemesRoute, async (
            string? language,
            string? q,
            SearchAdminLexemesQueryHandler handler,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(language ?? "es", q, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("SearchAdminLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<IReadOnlyList<AdminLexemeDto>>(StatusCodes.Status200OK);

        app.MapPost(AdminLexemesRoute, async (
            CreateAdminLexemeRequest request,
            CreateAdminLexemeCommandHandler handler,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            if (outcome.Value is AdminLexemeDto created)
            {
                // Pre-cache TTS audio for newly created lexeme (zero-quota, content-hashed)
                await speechService.PrewarmTextsAsync([created.Lemma], cancellationToken: ct);
            }
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/admin/lexemes/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminLexeme")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<AdminLexemeDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet(AdminLessonLexemesRoute, async (
            Guid id,
            GetAdminLessonLexemesQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminLessonLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK);

        app.MapPut(AdminLessonLexemesRoute, async (
            Guid id,
            ReplaceLessonLexemesRequest request,
            ReplaceAdminLessonLexemesCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("ReplaceAdminLessonLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces(StatusCodes.Status204NoContent);
    }
}
