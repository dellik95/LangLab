namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;

public sealed record LexemeLookupDto(
    string Term,
    string Lemma,
    string TargetLanguage,
    string Translation,
    string PartOfSpeech,
    string LevelCode,
    string? PronunciationIpa,
    string? GrammarNote,
    string ContextExample,
    string Source,
    Guid? LexemeId,
    Guid? SavedUserWordId);
