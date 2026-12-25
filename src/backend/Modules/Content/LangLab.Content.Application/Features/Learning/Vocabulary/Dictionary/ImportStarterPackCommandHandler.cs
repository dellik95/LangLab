using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed class ImportStarterPackCommandHandler(
    IPersonalDictionaryRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<int> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();

        var lexemes = await repository.SearchLexemesAsync(lang, query: null, limit: Math.Clamp(limit, 1, 30), cancellationToken);
        var existingWords = await repository.GetUserWordsAsync(userId, lang, locale, cancellationToken);
        var existingLexemeIds = existingWords
            .Where(w => w.LexemeId.HasValue)
            .Select(w => w.LexemeId!.Value)
            .ToHashSet();

        var added = 0;
        foreach (var lexeme in lexemes)
        {
            if (existingLexemeIds.Contains(lexeme.Id))
            {
                continue;
            }

            var tr = lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase));
            if (tr is null) continue;

            var outcome = UserWord.Create(
                userId,
                lang,
                lexeme.Lemma,
                tr.Translation,
                lexeme.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty,
                topic: $"CEFR {lexeme.LevelCode}",
                lexeme.LevelCode,
                lexeme.PartOfSpeech,
                lexeme.PronunciationIpa,
                WordSourceType.StarterPack,
                sourceId: lexeme.LevelCode,
                lexeme.Id,
                nowUtc,
                tr.InstructionLocale);

            if (outcome.Value is UserWord uw)
            {
                await repository.AddUserWordAsync(uw, cancellationToken);
                added++;
            }
        }

        if (added > 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return added;
    }
}
