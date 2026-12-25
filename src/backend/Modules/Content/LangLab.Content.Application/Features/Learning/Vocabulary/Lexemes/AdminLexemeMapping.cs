using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;

internal static class AdminLexemeMapping
{
    internal static AdminLexemeDto MapAdminLexeme(Lexeme l) =>
        new(
            l.Id,
            l.TargetLanguage.Value,
            l.Lemma,
            l.NormalizedLemma,
            l.PartOfSpeech,
            l.LevelCode,
            l.GrammarAttributesJson,
            l.PronunciationIpa,
            l.Translations.ToDictionary(t => t.InstructionLocale, t => t.Translation));
}
