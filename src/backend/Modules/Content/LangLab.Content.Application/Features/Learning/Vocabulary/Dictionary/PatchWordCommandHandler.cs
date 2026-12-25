using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary.DictionaryWordMapping;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed class PatchWordCommandHandler(
    IPersonalDictionaryRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<UserWordDto>> HandleAsync(
        Guid userId,
        Guid userWordId,
        PatchUserWordRequest request,
        CancellationToken cancellationToken = default,
        string? instructionLocale = null)
    {
        var word = await repository.FindUserWordByIdAsync(userWordId, cancellationToken);
        if (word is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.UserWordNotFound, "Word not found.");
        }

        if (word.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.UserWordForbidden, "You cannot modify another user's word.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        word.UpdatePersonalFields(
            request.Translation,
            request.Example,
            request.Topic,
            request.LevelCode,
            request.IsFavorite,
            nowUtc,
            instructionLocale);
        await repository.SaveChangesAsync(cancellationToken);

        return MapUserWordDto(word, nowUtc);
    }
}
