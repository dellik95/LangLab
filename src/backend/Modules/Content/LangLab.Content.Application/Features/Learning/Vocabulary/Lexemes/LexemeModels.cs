namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

public sealed record LessonLexemeItemDto(
    Guid LexemeId,
    string Lemma,
    string PartOfSpeech,
    string LevelCode,
    string? PronunciationIpa,
    string GrammarAttributesJson,
    string Translation,
    string? Notes,
    string ContextExample,
    int Position,
    Guid? SavedUserWordId);

public sealed record AdminLexemeDto(
    Guid Id,
    string TargetLanguage,
    string Lemma,
    string NormalizedLemma,
    string PartOfSpeech,
    string LevelCode,
    string GrammarAttributesJson,
    string? PronunciationIpa,
    IReadOnlyDictionary<string, string> Translations);

public sealed record CreateAdminLexemeRequest(
    string TargetLanguage,
    string Lemma,
    string PartOfSpeech,
    string LevelCode,
    string TranslationUk,
    string TranslationEn,
    string? Notes = null,
    string? GrammarAttributesJson = null,
    string? PronunciationIpa = null);

public sealed record LessonLexemeBindingItem(
    Guid LexemeId,
    string ContextExample);

public sealed record ReplaceLessonLexemesRequest(
    IReadOnlyList<LessonLexemeBindingItem> Items);
