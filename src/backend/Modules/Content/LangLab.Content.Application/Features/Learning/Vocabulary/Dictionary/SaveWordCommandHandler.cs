using static LangLab.Content.Application.Features.Learning.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.Decks;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary.DictionaryWordMapping;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;

public sealed class SaveWordCommandHandler(
    IPersonalDictionaryRepository repository,
    TimeProvider? timeProvider = null,
    IVocabularyDeckRepository? deckRepository = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<UserWordDto>> HandleAsync(
        Guid userId,
        SaveUserWordRequest request,
        string defaultTargetLanguage,
        string instructionLocale,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(request.TargetLanguage ?? defaultTargetLanguage);
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();

        string lemma;
        string translation;
        string? example = request.Example;
        string? topic = request.Topic;
        string? levelCode = request.LevelCode;
        string? partOfSpeech = request.PartOfSpeech;
        string? ipa = request.PronunciationIpa;
        var sourceType = request.SourceType;
        Guid? lexemeId = request.LexemeId;

        if (lexemeId is { } lid)
        {
            // Idempotent save from a Lexeme (lesson or starter list)
            var existing = await repository.FindUserWordByLexemeAsync(userId, lid, locale, cancellationToken);
            if (existing is not null)
            {
                await AttachToDeckIfRequestedAsync(userId, existing, request.DeckId, nowUtc, cancellationToken);
                return MapUserWordDto(existing, nowUtc);
            }

            var lexeme = await repository.FindLexemeByIdAsync(lid, cancellationToken);
            if (lexeme is null)
            {
                return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LexemeNotFound, "Lexeme not found.");
            }

            var tr = lexeme.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase));

            langCode = lexeme.TargetLanguage.Value;
            lemma = lexeme.Lemma;
            translation = string.IsNullOrWhiteSpace(request.Translation) ? (tr?.Translation ?? string.Empty) : request.Translation;
            example = string.IsNullOrWhiteSpace(request.Example)
                ? lexeme.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty
                : request.Example;
            levelCode ??= lexeme.LevelCode;
            partOfSpeech ??= lexeme.PartOfSpeech;
            ipa ??= lexeme.PronunciationIpa;
            if (sourceType == WordSourceType.Manual)
            {
                sourceType = WordSourceType.Lesson;
            }
        }
        else
        {
            lemma = request.Lemma ?? string.Empty;
            translation = request.Translation ?? string.Empty;
        }

        var createOutcome = UserWord.Create(
            userId,
            LanguageCode.FromTrusted(langCode),
            lemma,
            translation,
            example,
            topic,
            levelCode,
            partOfSpeech,
            ipa,
            sourceType,
            request.SourceId,
            lexemeId,
            nowUtc,
            locale);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var word = (UserWord)createOutcome.Value;
        await repository.AddUserWordAsync(word, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        await AttachToDeckIfRequestedAsync(userId, word, request.DeckId, nowUtc, cancellationToken);

        return MapUserWordDto(word, nowUtc);
    }

    private async Task AttachToDeckIfRequestedAsync(
        Guid userId,
        UserWord word,
        Guid? deckId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        if (deckId is not { } did || deckRepository is null)
        {
            return;
        }

        var deck = await deckRepository.FindDeckByIdAsync(did, cancellationToken);
        if (deck is null || deck.UserId != userId || deck.TargetLanguage != word.TargetLanguage)
        {
            return;
        }

        if (deck.AddWord(word.Id, nowUtc))
        {
            await deckRepository.SaveChangesAsync(cancellationToken);
        }
    }
}
