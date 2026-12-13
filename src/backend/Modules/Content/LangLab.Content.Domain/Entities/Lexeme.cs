using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class Lexeme : AuditableAggregateRoot<Guid>, ILanguageScoped
{
    private readonly List<LexemeTranslation> _translations = [];
    private readonly List<LessonLexeme> _lessonLinks = [];

    private Lexeme() { }

    public LanguageCode TargetLanguage { get; private set; }
    public string Lemma { get; private set; } = string.Empty;
    public string NormalizedLemma { get; private set; } = string.Empty;
    public string PartOfSpeech { get; private set; } = "noun";
    public string LevelCode { get; private set; } = "A1";
    public string GrammarAttributesJson { get; private set; } = "{}";
    public string? PronunciationIpa { get; private set; }

    public IReadOnlyCollection<LexemeTranslation> Translations => _translations.AsReadOnly();
    public IReadOnlyCollection<LessonLexeme> LessonLinks => _lessonLinks.AsReadOnly();

    public static Outcome<Lexeme> Create(
        LanguageCode targetLanguage,
        string lemma,
        string normalizedLemma,
        string partOfSpeech,
        string levelCode,
        string? grammarAttributesJson = null,
        string? pronunciationIpa = null)
    {
        var trimmed = lemma?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length > VocabularyLimits.LemmaMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "lemma",
                $"Lemma is required and must be at most {VocabularyLimits.LemmaMaxLength} characters.");
        }

        var pos = string.IsNullOrWhiteSpace(partOfSpeech) ? "phrase" : partOfSpeech.Trim().ToLowerInvariant();
        var norm = string.IsNullOrWhiteSpace(normalizedLemma) ? trimmed.ToLowerInvariant() : normalizedLemma.Trim();

        return new Lexeme
        {
            Id = Guid.CreateVersion7(),
            TargetLanguage = targetLanguage,
            Lemma = trimmed,
            NormalizedLemma = norm,
            PartOfSpeech = pos.Length > VocabularyLimits.PartOfSpeechMaxLength ? pos[..VocabularyLimits.PartOfSpeechMaxLength] : pos,
            LevelCode = string.IsNullOrWhiteSpace(levelCode) ? "A1" : levelCode.Trim().ToUpperInvariant(),
            GrammarAttributesJson = string.IsNullOrWhiteSpace(grammarAttributesJson) ? "{}" : grammarAttributesJson,
            PronunciationIpa = string.IsNullOrWhiteSpace(pronunciationIpa) ? null : pronunciationIpa.Trim()
        };
    }

    public void UpsertTranslation(string instructionLocale, string translation, string? notes = null)
    {
        var locale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim().ToLowerInvariant();
        var existing = _translations.FirstOrDefault(t => string.Equals(t.InstructionLocale, locale, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Update(translation, notes);
            return;
        }

        _translations.Add(LexemeTranslation.Create(Id, locale, translation, notes));
    }
}
