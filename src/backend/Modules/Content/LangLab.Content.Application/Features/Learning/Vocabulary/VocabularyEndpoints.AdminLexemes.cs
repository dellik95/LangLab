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
using LangLab.Speech.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Learning.Vocabulary;

public sealed partial class VocabularyEndpoints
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
            ISpeechSynthesizer speechService,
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

