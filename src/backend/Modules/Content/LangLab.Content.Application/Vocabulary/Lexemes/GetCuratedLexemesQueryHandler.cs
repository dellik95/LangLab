using static LangLab.Content.Application.Vocabulary.VocabularyLanguage;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;

namespace LangLab.Content.Application.Vocabulary.Lexemes;

public sealed class GetCuratedLexemesQueryHandler(ILexemeCatalogRepository repository)
{
    public async Task<IReadOnlyList<LessonLexemeItemDto>> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string instructionLocale,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var lexemes = await repository.SearchLexemesAsync(lang, search, limit: 50, cancellationToken);
        var userWords = await repository.GetUserWordsAsync(userId, lang, cancellationToken);
        var savedByLexeme = userWords
            .Where(w => w.LexemeId.HasValue)
            .ToDictionary(w => w.LexemeId!.Value, w => w.Id);

        return lexemes.Select((lex, idx) =>
        {
            var tr = lex.Translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase))
                ?? lex.Translations.FirstOrDefault();
            savedByLexeme.TryGetValue(lex.Id, out var savedId);

            return new LessonLexemeItemDto(
                lex.Id,
                lex.Lemma,
                lex.PartOfSpeech,
                lex.LevelCode,
                lex.PronunciationIpa,
                lex.GrammarAttributesJson,
                tr?.Translation ?? string.Empty,
                tr?.Notes,
                lex.LessonLinks.FirstOrDefault()?.ContextExample ?? string.Empty,
                idx + 1,
                savedId == Guid.Empty ? null : savedId);
        }).ToArray();
    }
}
