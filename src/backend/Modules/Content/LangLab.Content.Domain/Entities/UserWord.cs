using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class UserWord : Entity<Guid>, ILanguageScoped
{
    private UserWord() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid? LexemeId { get; private set; }
    public string Lemma { get; private set; } = string.Empty;
    public static string LookupKey(string lemma) => lemma.Trim().Trim('¡', '¿', '.', ',', '!', '?', ';', ':', '"', '\'', '«', '»', '(', ')', '[', ']').Normalize().ToLowerInvariant();

    public string? NormalizedLemma { get; private set; }
    public string? InstructionLocale { get; private set; }
    public string Translation { get; private set; } = string.Empty;
    public string Example { get; private set; } = string.Empty;
    public string Topic { get; private set; } = string.Empty;
    public string LevelCode { get; private set; } = "A1";
    public string PartOfSpeech { get; private set; } = "phrase";
    public string? PronunciationIpa { get; private set; }
    public WordSourceType SourceType { get; private set; } = WordSourceType.Manual;
    public string? SourceId { get; private set; }
    public bool IsFavorite { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private readonly List<VocabularyDeckItem> _deckLinks = [];

    public UserWordReviewState? ReviewState { get; private set; }
    public IReadOnlyCollection<VocabularyDeckItem> DeckLinks => _deckLinks;

    public UserWordReviewState EnsureReviewState(DateTimeOffset nowUtc) =>
        ReviewState ??= UserWordReviewState.CreateInitial(Id, nowUtc);

    public static Outcome<UserWord> Create(
        Guid userId,
        LanguageCode targetLanguage,
        string lemma,
        string translation,
        string? example,
        string? topic,
        string? levelCode,
        string? partOfSpeech,
        string? pronunciationIpa,
        WordSourceType sourceType,
        string? sourceId,
        Guid? lexemeId,
        DateTimeOffset nowUtc,
        string? instructionLocale = null)
    {
        var trimmedLemma = lemma?.Trim() ?? string.Empty;
        var trimmedTr = translation?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedLemma) || trimmedLemma.Length > VocabularyLimits.LemmaMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("lemma", "Word/lemma is required.");
        }

        if (string.IsNullOrWhiteSpace(trimmedTr) || trimmedTr.Length > VocabularyLimits.TranslationMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("translation", "Translation is required.");
        }

        var wordId = Guid.CreateVersion7();
        var word = new UserWord
        {
            Id = wordId,
            UserId = userId,
            TargetLanguage = targetLanguage,
            LexemeId = lexemeId,
            Lemma = trimmedLemma,
            NormalizedLemma = LookupKey(trimmedLemma),
            Translation = trimmedTr,
            InstructionLocale = instructionLocale,
            Example = (example ?? string.Empty).Trim(),
            Topic = string.IsNullOrWhiteSpace(topic) ? string.Empty : topic.Trim(),
            LevelCode = string.IsNullOrWhiteSpace(levelCode) ? "A1" : levelCode.Trim().ToUpperInvariant(),
            PartOfSpeech = string.IsNullOrWhiteSpace(partOfSpeech) ? string.Empty : partOfSpeech.Trim().ToLowerInvariant(),
            PronunciationIpa = string.IsNullOrWhiteSpace(pronunciationIpa) ? null : pronunciationIpa.Trim(),
            SourceType = sourceType,
            SourceId = string.IsNullOrWhiteSpace(sourceId) ? null : sourceId.Trim(),
            IsFavorite = false,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc,
            ReviewState = UserWordReviewState.CreateInitial(wordId, nowUtc)
        };

        return word;
    }

    public void UpdatePersonalFields(
        string? translation,
        string? example,
        string? topic,
        string? levelCode,
        bool? isFavorite,
        DateTimeOffset nowUtc,
        string? instructionLocale = null)
    {
        if (!string.IsNullOrWhiteSpace(translation))
        {
            Translation = translation.Trim();
            InstructionLocale ??= instructionLocale;
            NormalizedLemma ??= LookupKey(Lemma);
        }

        if (example is not null)
        {
            Example = example.Trim();
        }

        if (!string.IsNullOrWhiteSpace(topic))
        {
            Topic = topic.Trim();
        }

        if (!string.IsNullOrWhiteSpace(levelCode))
        {
            LevelCode = levelCode.Trim().ToUpperInvariant();
        }

        if (isFavorite.HasValue)
        {
            IsFavorite = isFavorite.Value;
        }

        UpdatedAtUtc = nowUtc;
    }
}
