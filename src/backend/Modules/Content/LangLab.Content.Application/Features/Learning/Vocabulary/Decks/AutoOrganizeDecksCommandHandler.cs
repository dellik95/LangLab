using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Decks;

public sealed class AutoOrganizeDecksCommandHandler(
    IVocabularyDeckRepository repository,
    TimeProvider? timeProvider = null)
{
    private static readonly (string Icon, string Color)[] Palette =
    [
        ("sparkles", "primary"),
        ("globe", "sky"),
        ("flame", "warm"),
        ("award", "success"),
        ("book-open", "violet"),
        ("compass", "rose")
    ];

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<AutoOrganizeDecksResponseDto> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));

        var existingDecks = (await repository.ListDecksAsync(userId, lang, cancellationToken)).ToList();
        var words = await repository.GetUserWordsAsync(userId, lang, instructionLocale, cancellationToken);
        var wordsById = words.ToDictionary(w => w.Id);

        var alreadyAssigned = existingDecks
            .SelectMany(d => d.Items.Select(i => i.UserWordId))
            .ToHashSet();

        var unassigned = words.Where(w => !alreadyAssigned.Contains(w.Id)).ToArray();
        if (unassigned.Length == 0)
        {
            return new AutoOrganizeDecksResponseDto(
                0,
                0,
                existingDecks
                    .OrderByDescending(d => d.IsPinned)
                    .ThenByDescending(d => d.UpdatedAtUtc)
                    .Select(d => VocabularyDeckMapping.MapDeckDto(d, wordsById, nowUtc))
                    .ToArray());
        }

        var decksByTitle = existingDecks.ToDictionary(d => d.Title, StringComparer.OrdinalIgnoreCase);
        var createdCount = 0;
        var assignedCount = 0;
        var paletteIdx = existingDecks.Count;

        var grouped = unassigned.GroupBy(
            w => !string.IsNullOrWhiteSpace(w.Topic)
                ? w.Topic.Trim()
                : $"{(string.IsNullOrWhiteSpace(w.LevelCode) ? "A1" : w.LevelCode.Trim().ToUpperInvariant())} · {(string.Equals(instructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "Core Words" : "Базові слова")}",
            StringComparer.OrdinalIgnoreCase);

        foreach (var group in grouped)
        {
            var title = group.Key.Length > VocabularyLimits.DeckTitleMaxLength
                ? group.Key[..VocabularyLimits.DeckTitleMaxLength]
                : group.Key;

            if (!decksByTitle.TryGetValue(title, out var deck))
            {
                if (existingDecks.Count >= VocabularyLimits.MaxDecksPerLanguage)
                {
                    break;
                }

                var (icon, color) = Palette[paletteIdx++ % Palette.Length];
                var created = VocabularyDeck.Create(userId, lang, title, string.Empty, icon, color, nowUtc);
                if (created.Value is not VocabularyDeck newDeck)
                {
                    continue;
                }

                await repository.AddDeckAsync(newDeck, cancellationToken);
                existingDecks.Add(newDeck);
                decksByTitle[title] = newDeck;
                deck = newDeck;
                createdCount++;
            }

            foreach (var word in group)
            {
                if (deck.AddWord(word.Id, nowUtc))
                {
                    assignedCount++;
                }
            }
        }

        if (createdCount > 0 || assignedCount > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var dtos = existingDecks
            .OrderByDescending(d => d.IsPinned)
            .ThenByDescending(d => d.UpdatedAtUtc)
            .Select(d => VocabularyDeckMapping.MapDeckDto(d, wordsById, nowUtc))
            .ToArray();

        return new AutoOrganizeDecksResponseDto(createdCount, assignedCount, dtos);
    }
}
