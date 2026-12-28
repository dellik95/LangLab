using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed class DeleteWordCommandHandler(IPersonalDictionaryRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        Guid userWordId,
        CancellationToken cancellationToken = default)
    {
        var word = await repository.FindUserWordByIdAsync(userWordId, cancellationToken);
        if (word is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.UserWordNotFound, "Word not found.");
        }

        if (word.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.UserWordForbidden, "You cannot delete another user's word.");
        }

        await repository.RemoveUserWordAsync(word, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }
}
