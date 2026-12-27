using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.ValueObjects;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class GetDecksQueryHandler(
    IVocabularyDeckRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<VocabularyDecksResponseDto> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));

        var decks = await repository.ListDecksAsync(userId, lang, cancellationToken);
        var words = await repository.GetUserWordsAsync(userId, lang, instructionLocale, cancellationToken);
        var wordsById = words.ToDictionary(w => w.Id);

        var assignedWordIds = new HashSet<Guid>();
        foreach (var deck in decks)
        {
            foreach (var item in deck.Items)
            {
                if (wordsById.ContainsKey(item.UserWordId))
                {
                    assignedWordIds.Add(item.UserWordId);
                }
            }
        }

        var deckDtos = decks
            .OrderByDescending(d => d.IsPinned)
            .ThenByDescending(d => d.UpdatedAtUtc)
            .Select(d => VocabularyDeckMapping.MapDeckDto(d, wordsById, nowUtc))
            .ToArray();

        var unassignedCount = Math.Max(0, words.Count - assignedWordIds.Count);

        return new VocabularyDecksResponseDto(
            lang.Value,
            words.Count,
            unassignedCount,
            deckDtos);
    }
}
