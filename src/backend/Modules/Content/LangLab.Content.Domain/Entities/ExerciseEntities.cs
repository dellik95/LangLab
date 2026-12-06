using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Exercise : AuditableAggregateRoot<Guid>, ILanguageScoped
{
    private readonly List<ExerciseOption> _options = [];
    private readonly List<LessonExercise> _lessonLinks = [];

    private Exercise() { }

    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string LevelCode { get; private set; } = "A1";
    public ExerciseType Type { get; private set; }
    public ExerciseDifficulty Difficulty { get; private set; } = ExerciseDifficulty.Easy;
    public AccentPolicy AccentPolicy { get; private set; } = AccentPolicy.Lenient;
    public TranslationDirection? Direction { get; private set; }
    public string Topic { get; private set; } = string.Empty;
    public string Prompt { get; private set; } = string.Empty;
    public string? Hint { get; private set; }
    public string Explanation { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string AnswerKeyJson { get; private set; } = "{}";
    public PublicationStatus Status { get; private set; } = PublicationStatus.Published;
    public string? SourceKey { get; private set; }
    public int Version { get; private set; } = 1;

    public IReadOnlyCollection<ExerciseOption> Options => _options.AsReadOnly();
    public IReadOnlyCollection<LessonExercise> LessonLinks => _lessonLinks.AsReadOnly();

    public static Outcome<Exercise> Create(
        LanguageCode targetLanguage,
        string instructionLocale,
        Level level,
        ExerciseType type,
        ExerciseDifficulty difficulty,
        AccentPolicy accentPolicy,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        PublicationStatus status = PublicationStatus.Published,
        TranslationDirection? direction = null,
        string? sourceKey = null,
        IEnumerable<string>? options = null)
    {
        var trimmedPrompt = prompt?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedPrompt) || trimmedPrompt.Length > ExerciseLimits.PromptMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "prompt",
                $"Prompt is required and must be at most {ExerciseLimits.PromptMaxLength} characters.");
        }

        var optionList = options?.Select(o => o.Trim()).Where(o => o.Length > 0).ToArray() ?? [];
        if (type == ExerciseType.MultipleChoice &&
            (optionList.Length < ExerciseLimits.MinOptionsCount || optionList.Length > ExerciseLimits.MaxOptionsCount))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "options",
                $"Multiple choice exercises must have between {ExerciseLimits.MinOptionsCount} and {ExerciseLimits.MaxOptionsCount} options.");
        }

        var exercise = new Exercise
        {
            Id = Guid.CreateVersion7(),
            TargetLanguage = targetLanguage,
            InstructionLocale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim(),
            LevelScale = level.Scale,
            LevelCode = level.Code,
            Type = type,
            Difficulty = difficulty,
            AccentPolicy = accentPolicy,
            Direction = direction,
            Topic = (topic ?? string.Empty).Trim().Length > ExerciseLimits.TopicMaxLength
                ? topic!.Trim()[..ExerciseLimits.TopicMaxLength]
                : (topic ?? string.Empty).Trim(),
            Prompt = trimmedPrompt,
            Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim(),
            Explanation = (explanation ?? string.Empty).Trim(),
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
            AnswerKeyJson = string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson,
            Status = status,
            SourceKey = string.IsNullOrWhiteSpace(sourceKey) ? null : sourceKey.Trim(),
            Version = 1
        };

        for (var i = 0; i < optionList.Length; i++)
        {
            exercise._options.Add(ExerciseOption.Create(exercise.Id, optionList[i], i + 1));
        }

        return exercise;
    }

    public CommandOutcome Update(
        Level level,
        ExerciseType type,
        ExerciseDifficulty difficulty,
        AccentPolicy accentPolicy,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        PublicationStatus status,
        int expectedVersion,
        TranslationDirection? direction = null,
        IEnumerable<string>? options = null)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.ExerciseVersionConflict,
                "Exercise has been modified by another user.");
        }

        var trimmedPrompt = prompt?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedPrompt) || trimmedPrompt.Length > ExerciseLimits.PromptMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "prompt",
                $"Prompt is required and must be at most {ExerciseLimits.PromptMaxLength} characters.");
        }

        var optionList = options?.Select(o => o.Trim()).Where(o => o.Length > 0).ToArray() ?? [];
        if (type == ExerciseType.MultipleChoice &&
            (optionList.Length < ExerciseLimits.MinOptionsCount || optionList.Length > ExerciseLimits.MaxOptionsCount))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "options",
                $"Multiple choice exercises must have between {ExerciseLimits.MinOptionsCount} and {ExerciseLimits.MaxOptionsCount} options.");
        }

        LevelScale = level.Scale;
        LevelCode = level.Code;
        Type = type;
        Difficulty = difficulty;
        AccentPolicy = accentPolicy;
        Direction = direction;
        Topic = (topic ?? string.Empty).Trim();
        Prompt = trimmedPrompt;
        Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim();
        Explanation = (explanation ?? string.Empty).Trim();
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        AnswerKeyJson = string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson;
        Status = status;

        _options.Clear();
        for (var i = 0; i < optionList.Length; i++)
        {
            _options.Add(ExerciseOption.Create(Id, optionList[i], i + 1));
        }

        Version++;
        return Success.Value;
    }
}

public sealed class ExerciseOption : Entity<Guid>
{
    private ExerciseOption() { }

    public Guid ExerciseId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public int Position { get; private set; } = 1;

    public static ExerciseOption Create(Guid exerciseId, string text, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        ExerciseId = exerciseId,
        Text = text.Trim(),
        Position = Math.Max(1, position)
    };
}

public sealed class LessonExercise : Entity<Guid>
{
    private LessonExercise() { }

    public Guid LessonId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; } = 1;

    public static LessonExercise Create(Guid lessonId, Guid exerciseId, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        LessonId = lessonId,
        ExerciseId = exerciseId,
        Position = Math.Max(1, position)
    };
}

public sealed class ExerciseSession : Entity<Guid>, ILanguageScoped
{
    private readonly List<ExerciseSessionItem> _items = [];
    private readonly List<ExerciseAttempt> _attempts = [];

    private ExerciseSession() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid? LessonId { get; private set; }
    public string? CourseSlug { get; private set; }
    public string Mode { get; private set; } = "mixed";
    public ExerciseSessionStatus Status { get; private set; } = ExerciseSessionStatus.InProgress;
    public Guid? SourceSessionId { get; private set; }
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset LastActivityAtUtc { get; private set; }
    public int TotalItems { get; private set; }
    public int CorrectItems { get; private set; }
    public int ScorePercent { get; private set; }
    public int XpAwarded { get; private set; }

    public IReadOnlyCollection<ExerciseSessionItem> Items => _items.AsReadOnly();
    public IReadOnlyCollection<ExerciseAttempt> Attempts => _attempts.AsReadOnly();

    public static ExerciseSession Create(
        Guid userId,
        LanguageCode targetLanguage,
        string mode,
        DateTimeOffset nowUtc,
        Guid? lessonId = null,
        string? courseSlug = null,
        Guid? sourceSessionId = null) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        LessonId = lessonId,
        CourseSlug = string.IsNullOrWhiteSpace(courseSlug) ? null : courseSlug.Trim(),
        Mode = string.IsNullOrWhiteSpace(mode) ? "mixed" : mode.Trim().ToLowerInvariant(),
        Status = ExerciseSessionStatus.InProgress,
        SourceSessionId = sourceSessionId,
        StartedAtUtc = nowUtc,
        LastActivityAtUtc = nowUtc,
        TotalItems = 0,
        CorrectItems = 0,
        ScorePercent = 0,
        XpAwarded = 0
    };

    public ExerciseSessionItem AddItem(
        Guid exerciseId,
        int exerciseVersion,
        ExerciseType exerciseType,
        AccentPolicy accentPolicy,
        string promptSnapshotJson,
        string answerKeySnapshotJson,
        int position)
    {
        var item = ExerciseSessionItem.Create(
            Id,
            exerciseId,
            exerciseVersion,
            exerciseType,
            accentPolicy,
            promptSnapshotJson,
            answerKeySnapshotJson,
            position);
        _items.Add(item);
        TotalItems = _items.Count;
        return item;
    }

    public void Touch(DateTimeOffset nowUtc)
    {
        LastActivityAtUtc = nowUtc;
    }

    public void MarkAbandonedIfExpired(DateTimeOffset nowUtc)
    {
        if (Status == ExerciseSessionStatus.InProgress &&
            nowUtc - LastActivityAtUtc > TimeSpan.FromDays(ExerciseLimits.SessionAbandonDays))
        {
            Status = ExerciseSessionStatus.Abandoned;
        }
    }

    public void Complete(int correctItems, int scorePercent, int xpAwarded, DateTimeOffset nowUtc)
    {
        Status = ExerciseSessionStatus.Completed;
        CorrectItems = Math.Clamp(correctItems, 0, TotalItems);
        ScorePercent = Math.Clamp(scorePercent, 0, 100);
        XpAwarded = Math.Max(0, xpAwarded);
        CompletedAtUtc ??= nowUtc;
        LastActivityAtUtc = nowUtc;
    }
}

public sealed class ExerciseSessionItem : Entity<Guid>
{
    private ExerciseSessionItem() { }

    public Guid SessionId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int ExerciseVersion { get; private set; } = 1;
    public ExerciseType ExerciseType { get; private set; }
    public AccentPolicy AccentPolicy { get; private set; } = AccentPolicy.Lenient;
    public int Position { get; private set; } = 1;
    public string PromptSnapshotJson { get; private set; } = "{}";
    public string AnswerKeySnapshotJson { get; private set; } = "{}";
    public bool IsAnswered { get; private set; }
    public bool IsCorrect { get; private set; }
    public bool IsSkipped { get; private set; }
    public double Score { get; private set; }
    public bool UsedHint { get; private set; }
    public bool AccentWarning { get; private set; }
    public string GradeStatus { get; private set; } = "Graded";
    public string? DraftAnswerJson { get; private set; }
    public string? LastFeedbackJson { get; private set; }

    public static ExerciseSessionItem Create(
        Guid sessionId,
        Guid exerciseId,
        int exerciseVersion,
        ExerciseType exerciseType,
        AccentPolicy accentPolicy,
        string promptSnapshotJson,
        string answerKeySnapshotJson,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        SessionId = sessionId,
        ExerciseId = exerciseId,
        ExerciseVersion = exerciseVersion,
        ExerciseType = exerciseType,
        AccentPolicy = accentPolicy,
        Position = Math.Max(1, position),
        PromptSnapshotJson = promptSnapshotJson,
        AnswerKeySnapshotJson = answerKeySnapshotJson,
        GradeStatus = "Pending"
    };

    public void RecordEvaluation(bool isCorrect, double score, bool usedHint, bool accentWarning, string feedbackJson)
    {
        IsAnswered = true;
        IsSkipped = false;
        IsCorrect = isCorrect;
        Score = Math.Clamp(score, 0.0, 1.0);
        UsedHint = usedHint;
        AccentWarning = accentWarning;
        GradeStatus = "Graded";
        DraftAnswerJson = null;
        LastFeedbackJson = feedbackJson;
    }

    public void RecordProviderUnavailable(string draftAnswerJson, string feedbackJson)
    {
        IsAnswered = false;
        IsSkipped = false;
        GradeStatus = "ProviderUnavailable";
        DraftAnswerJson = draftAnswerJson;
        LastFeedbackJson = feedbackJson;
    }

    public void MarkSkipped(string? feedbackJson = null)
    {
        IsAnswered = true;
        IsSkipped = true;
        IsCorrect = false;
        Score = 0.0;
        GradeStatus = "Skipped";
        LastFeedbackJson = feedbackJson ?? LastFeedbackJson;
    }
}

public sealed class ExerciseAttempt : Entity<Guid>
{
    private ExerciseAttempt() { }

    public Guid SessionId { get; private set; }
    public Guid SessionItemId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string SubmittedAnswerJson { get; private set; } = "{}";
    public double Score { get; private set; }
    public bool IsCorrect { get; private set; }
    public bool UsedHint { get; private set; }
    public bool AccentWarning { get; private set; }
    public string FeedbackJson { get; private set; } = "{}";
    public DateTimeOffset SubmittedAtUtc { get; private set; }

    public static ExerciseAttempt Create(
        Guid sessionId,
        Guid sessionItemId,
        string requestId,
        string submittedAnswerJson,
        double score,
        bool isCorrect,
        bool usedHint,
        bool accentWarning,
        string feedbackJson,
        DateTimeOffset submittedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        SessionId = sessionId,
        SessionItemId = sessionItemId,
        RequestId = requestId.Trim(),
        SubmittedAnswerJson = submittedAnswerJson,
        Score = Math.Clamp(score, 0.0, 1.0),
        IsCorrect = isCorrect,
        UsedHint = usedHint,
        AccentWarning = accentWarning,
        FeedbackJson = feedbackJson,
        SubmittedAtUtc = submittedAtUtc
    };
}
