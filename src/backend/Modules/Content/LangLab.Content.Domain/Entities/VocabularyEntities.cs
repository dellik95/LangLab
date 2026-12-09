using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class CourseEnrollment : Entity<Guid>
{
    private CourseEnrollment() { }

    public Guid UserId { get; private set; }
    public Guid CourseId { get; private set; }
    public DateTimeOffset StartedAtUtc { get; private set; }

    public static CourseEnrollment Create(Guid userId, Guid courseId, DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        CourseId = courseId,
        StartedAtUtc = nowUtc
    };
}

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

public sealed class LexemeTranslation : Entity<Guid>
{
    private LexemeTranslation() { }

    public Guid LexemeId { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string Translation { get; private set; } = string.Empty;
    public string? Notes { get; private set; }

    public static LexemeTranslation Create(Guid lexemeId, string instructionLocale, string translation, string? notes = null) => new()
    {
        Id = Guid.CreateVersion7(),
        LexemeId = lexemeId,
        InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
        Translation = translation.Trim(),
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
    };

    public void Update(string translation, string? notes)
    {
        Translation = translation.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

public sealed class LessonLexeme : Entity<Guid>
{
    private LessonLexeme() { }

    public Guid LessonId { get; private set; }
    public Guid LexemeId { get; private set; }
    public int Position { get; private set; } = 1;
    public string ContextExample { get; private set; } = string.Empty;

    public static LessonLexeme Create(Guid lessonId, Guid lexemeId, int position, string contextExample) => new()
    {
        Id = Guid.CreateVersion7(),
        LessonId = lessonId,
        LexemeId = lexemeId,
        Position = Math.Max(1, position),
        ContextExample = (contextExample ?? string.Empty).Trim()
    };
}

public sealed class UserWord : Entity<Guid>, ILanguageScoped
{
    private UserWord() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid? LexemeId { get; private set; }
    public string Lemma { get; private set; } = string.Empty;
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

    public UserWordReviewState? ReviewState { get; private set; }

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
        DateTimeOffset nowUtc)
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
            Translation = trimmedTr,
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
        DateTimeOffset nowUtc)
    {
        if (!string.IsNullOrWhiteSpace(translation))
        {
            Translation = translation.Trim();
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

public sealed class UserWordReviewState
{
    private UserWordReviewState() { }

    public Guid UserWordId { get; private set; }
    public string AlgorithmVersion { get; private set; } = VocabularyLimits.Fsrs5AlgorithmVersion;
    public SrsCardState State { get; private set; } = SrsCardState.New;
    public DateTimeOffset DueAtUtc { get; private set; }
    public double IntervalDays { get; private set; }
    public double Stability { get; private set; }
    public double Difficulty { get; private set; } = 5.0;
    public int Repetitions { get; private set; }
    public int Lapses { get; private set; }
    public DateTimeOffset? LastReviewedAtUtc { get; private set; }

    public static UserWordReviewState CreateInitial(Guid userWordId, DateTimeOffset nowUtc)
    {
        var init = Fsrs5Scheduler.CreateInitial(nowUtc);
        return new UserWordReviewState
        {
            UserWordId = userWordId,
            AlgorithmVersion = VocabularyLimits.Fsrs5AlgorithmVersion,
            State = init.State,
            DueAtUtc = init.DueAtUtc,
            IntervalDays = init.IntervalDays,
            Stability = init.Stability,
            Difficulty = init.Difficulty,
            Repetitions = init.Repetitions,
            Lapses = init.Lapses,
            LastReviewedAtUtc = init.LastReviewedAtUtc
        };
    }

    public Fsrs5State ToFsrs5State() =>
        new(State, Stability, Difficulty, IntervalDays, Repetitions, Lapses, DueAtUtc, LastReviewedAtUtc);

    public Fsrs5ScheduleResult ApplyRating(SrsRating rating, DateTimeOffset nowUtc)
    {
        var result = Fsrs5Scheduler.Schedule(ToFsrs5State(), rating, nowUtc);
        State = result.NextState.State;
        Stability = result.NextState.Stability;
        Difficulty = result.NextState.Difficulty;
        IntervalDays = result.NextState.IntervalDays;
        Repetitions = result.NextState.Repetitions;
        Lapses = result.NextState.Lapses;
        DueAtUtc = result.NextState.DueAtUtc;
        LastReviewedAtUtc = result.NextState.LastReviewedAtUtc;
        return result;
    }
}

public sealed class WordReviewEvent : Entity<Guid>
{
    private WordReviewEvent() { }

    public Guid UserId { get; private set; }
    public Guid UserWordId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public SrsRating Rating { get; private set; }
    public string AlgorithmVersion { get; private set; } = VocabularyLimits.Fsrs5AlgorithmVersion;
    public DateTimeOffset PreviousDueAtUtc { get; private set; }
    public DateTimeOffset NextDueAtUtc { get; private set; }
    public double NewIntervalDays { get; private set; }
    public DateTimeOffset ReviewedAtUtc { get; private set; }

    public static WordReviewEvent Create(
        Guid userId,
        Guid userWordId,
        string requestId,
        SrsRating rating,
        DateTimeOffset previousDueAtUtc,
        DateTimeOffset nextDueAtUtc,
        double newIntervalDays,
        DateTimeOffset reviewedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        UserWordId = userWordId,
        RequestId = requestId.Trim(),
        Rating = rating,
        AlgorithmVersion = VocabularyLimits.Fsrs5AlgorithmVersion,
        PreviousDueAtUtc = previousDueAtUtc,
        NextDueAtUtc = nextDueAtUtc,
        NewIntervalDays = newIntervalDays,
        ReviewedAtUtc = reviewedAtUtc
    };
}
