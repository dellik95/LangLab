using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Grammar.GrammarRules;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class UpdateTopicCommandHandler(IGrammarRepository grammarRepository)
{
    public async Task<Outcome<GrammarTopicDetailDto>> HandleAsync(
        Guid id,
        UpdateGrammarTopicRequest request,
        CancellationToken cancellationToken = default)
    {
        var topic = await grammarRepository.FindByIdAsync(id, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        topic.Update(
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

        if (request.Examples is not null)
        {
            topic.ClearExamples();
            for (var i = 0; i < request.Examples.Count; i++)
            {
                var ex = request.Examples[i];
                topic.AddExample(ex.TargetText, ex.TranslationUk, ex.TranslationEn, ex.NoteUk, ex.NoteEn, i + 1);
            }
        }

        await grammarRepository.SaveChangesAsync(cancellationToken);
        return MapDetail(topic);
    }
}
