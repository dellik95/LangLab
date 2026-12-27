using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class CreateDeckCommandHandler(
    IVocabularyDeckRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<VocabularyDeckDto>> HandleAsync(
        Guid userId,
        CreateVocabularyDeckRequest request,
        string defaultTargetLanguage,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(request.TargetLanguage ?? defaultTargetLanguage));

        var existing = await repository.ListDecksAsync(userId, lang, cancellationToken);
        if (existing.Count >= VocabularyLimits.MaxDecksPerLanguage)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "title",
                $"Maximum of {VocabularyLimits.MaxDecksPerLanguage} study modules per language reached.");
        }

        var createdOutcome = VocabularyDeck.Create(
            userId,
            lang,
            request.Title,
            request.Description,
            request.Icon,
            request.Color,
            nowUtc);

        if (createdOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var deck = (VocabularyDeck)createdOutcome.Value;
        var userWords = await repository.GetUserWordsAsync(userId, lang, instructionLocale, cancellationToken);
        var wordsById = userWords.ToDictionary(w => w.Id);

        if (request.WordIds is { Count: > 0 })
        {
            foreach (var wordId in request.WordIds.Distinct())
            {
                if (wordsById.ContainsKey(wordId))
                {
                    deck.AddWord(wordId, nowUtc);
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.FromTopic))
        {
            var topic = request.FromTopic.Trim();
            foreach (var word in userWords.Where(w => string.Equals(w.Topic, topic, StringComparison.OrdinalIgnoreCase)))
            {
                deck.AddWord(word.Id, nowUtc);
            }
        }

        await repository.AddDeckAsync(deck, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return VocabularyDeckMapping.MapDeckDto(deck, wordsById, nowUtc);
    }
}
