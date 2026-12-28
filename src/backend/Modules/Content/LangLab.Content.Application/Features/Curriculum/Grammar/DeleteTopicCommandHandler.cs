using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class DeleteTopicCommandHandler(IGrammarRepository grammarRepository)
{
    public async Task<CommandOutcome> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var topic = await grammarRepository.FindByIdAsync(id, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        await grammarRepository.DeleteAsync(topic, cancellationToken);
        await grammarRepository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }
}
