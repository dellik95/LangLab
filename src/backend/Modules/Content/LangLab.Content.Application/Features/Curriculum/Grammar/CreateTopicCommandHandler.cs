using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.Grammar.GrammarRules;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class CreateTopicCommandHandler(IGrammarRepository grammarRepository)
{
    public async Task<Outcome<GrammarTopicDetailDto>> HandleAsync(
        CreateGrammarTopicRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        var lang = (LanguageCode)langOutcome.Value;
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug))
        {
            return (DomainFailure)ValidationFailure.ForField("slug", "Slug is required.");
        }

        if (await grammarRepository.SlugExistsAsync(lang, slug, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.GrammarTopicDuplicateSlug, $"Grammar topic slug '{slug}' already exists.");
        }

        var topic = GrammarTopic.Create(
            lang,
            slug,
            request.TitleUk,
            request.TitleEn,
            request.Category,
            request.LevelCode,
            request.SummaryUk,
            request.SummaryEn,
            request.ExplanationUk,
            request.ExplanationEn,
            request.Formula,
            request.RulesJson ?? "[]",
            request.CommonMistakesJson ?? "[]",
            request.Position,
            request.Status);

        if (request.Examples is { Count: > 0 })
        {
            for (var i = 0; i < request.Examples.Count; i++)
            {
                var ex = request.Examples[i];
                topic.AddExample(ex.TargetText, ex.TranslationUk, ex.TranslationEn, ex.NoteUk, ex.NoteEn, i + 1);
            }
        }

        await grammarRepository.AddAsync(topic, cancellationToken);
        await grammarRepository.SaveChangesAsync(cancellationToken);
        return MapDetail(topic);
    }
}
