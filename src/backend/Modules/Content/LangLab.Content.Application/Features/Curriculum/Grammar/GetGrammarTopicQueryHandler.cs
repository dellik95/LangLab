using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Grammar.GrammarRules;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class GetGrammarTopicQueryHandler(IGrammarRepository grammarRepository)
{
    public async Task<Outcome<GrammarTopicDetailDto>> HandleAsync(
        string? targetLanguage,
        string slug,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var topic = await grammarRepository.FindBySlugAsync(lang, slug.Trim().ToLowerInvariant(), includeDrafts: false, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        return MapDetail(topic);
    }
}
