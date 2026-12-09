using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

// --- Grammar Reference (#36 [V03]) ---

public sealed class GrammarTopic : AuditableAggregateRoot<Guid>
{
    private readonly List<GrammarExample> _examples = [];
    private readonly List<GrammarExerciseLink> _exerciseLinks = [];

    private GrammarTopic() { }

    public LanguageCode TargetLanguage { get; private set; }
    public string Slug { get; private set; } = string.Empty;
    public string TitleUk { get; private set; } = string.Empty;
    public string TitleEn { get; private set; } = string.Empty;
    public string Category { get; private set; } = "verbs";
    public string LevelCode { get; private set; } = "A1";
    public string SummaryUk { get; private set; } = string.Empty;
    public string SummaryEn { get; private set; } = string.Empty;
    public string ExplanationUk { get; private set; } = string.Empty;
    public string ExplanationEn { get; private set; } = string.Empty;
    public string? Formula { get; private set; }
    public string RulesJson { get; private set; } = "[]";
    public string CommonMistakesJson { get; private set; } = "[]";
    public int Position { get; private set; } = 1;
    public PublicationStatus Status { get; private set; } = PublicationStatus.Published;

    public IReadOnlyCollection<GrammarExample> Examples => _examples;
    public IReadOnlyCollection<GrammarExerciseLink> ExerciseLinks => _exerciseLinks;

    public static GrammarTopic Create(
        LanguageCode targetLanguage,
        string slug,
        string titleUk,
        string titleEn,
        string category,
        string levelCode,
        string summaryUk,
        string summaryEn,
        string explanationUk,
        string explanationEn,
        string? formula,
        string rulesJson,
        string commonMistakesJson,
        int position,
        PublicationStatus status = PublicationStatus.Published) => new()
    {
        Id = Guid.CreateVersion7(),
        TargetLanguage = targetLanguage,
        Slug = slug.Trim().ToLowerInvariant(),
        TitleUk = titleUk.Trim(),
        TitleEn = titleEn.Trim(),
        Category = string.IsNullOrWhiteSpace(category) ? "general" : category.Trim().ToLowerInvariant(),
        LevelCode = string.IsNullOrWhiteSpace(levelCode) ? "A1" : levelCode.Trim().ToUpperInvariant(),
        SummaryUk = summaryUk.Trim(),
        SummaryEn = summaryEn.Trim(),
        ExplanationUk = explanationUk.Trim(),
        ExplanationEn = explanationEn.Trim(),
        Formula = string.IsNullOrWhiteSpace(formula) ? null : formula.Trim(),
        RulesJson = string.IsNullOrWhiteSpace(rulesJson) ? "[]" : rulesJson,
        CommonMistakesJson = string.IsNullOrWhiteSpace(commonMistakesJson) ? "[]" : commonMistakesJson,
        Position = Math.Max(1, position),
        Status = status
    };

    public void Update(
        string titleUk,
        string titleEn,
        string category,
        string levelCode,
        string summaryUk,
        string summaryEn,
        string explanationUk,
        string explanationEn,
        string? formula,
        string rulesJson,
        string commonMistakesJson,
        int position,
        PublicationStatus status)
    {
        TitleUk = titleUk.Trim();
        TitleEn = titleEn.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? "general" : category.Trim().ToLowerInvariant();
        LevelCode = string.IsNullOrWhiteSpace(levelCode) ? "A1" : levelCode.Trim().ToUpperInvariant();
        SummaryUk = summaryUk.Trim();
        SummaryEn = summaryEn.Trim();
        ExplanationUk = explanationUk.Trim();
        ExplanationEn = explanationEn.Trim();
        Formula = string.IsNullOrWhiteSpace(formula) ? null : formula.Trim();
        RulesJson = string.IsNullOrWhiteSpace(rulesJson) ? "[]" : rulesJson;
        CommonMistakesJson = string.IsNullOrWhiteSpace(commonMistakesJson) ? "[]" : commonMistakesJson;
        Position = Math.Max(1, position);
        Status = status;
    }

    public GrammarExample AddExample(
        string targetText,
        string translationUk,
        string translationEn,
        string? noteUk,
        string? noteEn,
        int position)
    {
        var ex = GrammarExample.Create(Id, targetText, translationUk, translationEn, noteUk, noteEn, position);
        _examples.Add(ex);
        return ex;
    }

    public void ClearExamples() => _examples.Clear();
}

public sealed class GrammarExample : Entity<Guid>
{
    private GrammarExample() { }

    public Guid GrammarTopicId { get; private set; }
    public string TargetText { get; private set; } = string.Empty;
    public string TranslationUk { get; private set; } = string.Empty;
    public string TranslationEn { get; private set; } = string.Empty;
    public string? NoteUk { get; private set; }
    public string? NoteEn { get; private set; }
    public int Position { get; private set; } = 1;

    public static GrammarExample Create(
        Guid grammarTopicId,
        string targetText,
        string translationUk,
        string translationEn,
        string? noteUk,
        string? noteEn,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        GrammarTopicId = grammarTopicId,
        TargetText = targetText.Trim(),
        TranslationUk = translationUk.Trim(),
        TranslationEn = translationEn.Trim(),
        NoteUk = string.IsNullOrWhiteSpace(noteUk) ? null : noteUk.Trim(),
        NoteEn = string.IsNullOrWhiteSpace(noteEn) ? null : noteEn.Trim(),
        Position = Math.Max(1, position)
    };
}

public sealed class GrammarExerciseLink : Entity<Guid>
{
    private GrammarExerciseLink() { }

    public Guid GrammarTopicId { get; private set; }
    public Guid ExerciseId { get; private set; }
    public int Position { get; private set; } = 1;

    public static GrammarExerciseLink Create(Guid grammarTopicId, Guid exerciseId, int position) => new()
    {
        Id = Guid.CreateVersion7(),
        GrammarTopicId = grammarTopicId,
        ExerciseId = exerciseId,
        Position = Math.Max(1, position)
    };
}

// --- Achievements & Daily Challenges (#33 [G04]) ---

public sealed class AchievementDefinition : Entity<Guid>
{
    private AchievementDefinition() { }

    public string Code { get; private set; } = string.Empty;
    public string Category { get; private set; } = "progress";
    public string Icon { get; private set; } = "🏆";
    public string TitleUk { get; private set; } = string.Empty;
    public string TitleEn { get; private set; } = string.Empty;
    public string DescriptionUk { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public string MetricKey { get; private set; } = "lessons_completed";
    public int TargetValue { get; private set; } = 1;
    public int XpReward { get; private set; } = 25;
    public int Position { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;

    public static AchievementDefinition Create(
        string code,
        string category,
        string icon,
        string titleUk,
        string titleEn,
        string descriptionUk,
        string descriptionEn,
        string metricKey,
        int targetValue,
        int xpReward,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        Code = code.Trim().ToLowerInvariant(),
        Category = category.Trim().ToLowerInvariant(),
        Icon = icon.Trim(),
        TitleUk = titleUk.Trim(),
        TitleEn = titleEn.Trim(),
        DescriptionUk = descriptionUk.Trim(),
        DescriptionEn = descriptionEn.Trim(),
        MetricKey = metricKey.Trim().ToLowerInvariant(),
        TargetValue = Math.Max(1, targetValue),
        XpReward = Math.Max(0, xpReward),
        Position = Math.Max(1, position),
        IsActive = true
    };
}

public sealed class UserAchievement : Entity<Guid>
{
    private UserAchievement() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid AchievementId { get; private set; }
    public int ProgressValue { get; private set; }
    public int TargetValue { get; private set; }
    public DateTimeOffset? UnlockedAtUtc { get; private set; }
    public int XpAwarded { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public bool IsUnlocked => UnlockedAtUtc.HasValue;

    public static UserAchievement Create(
        Guid userId,
        LanguageCode targetLanguage,
        Guid achievementId,
        int progressValue,
        int targetValue,
        int xpReward,
        DateTimeOffset nowUtc)
    {
        var clamped = Math.Max(0, progressValue);
        var unlocked = clamped >= targetValue;
        return new UserAchievement
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            AchievementId = achievementId,
            ProgressValue = clamped,
            TargetValue = Math.Max(1, targetValue),
            UnlockedAtUtc = unlocked ? nowUtc : null,
            XpAwarded = unlocked ? xpReward : 0,
            UpdatedAtUtc = nowUtc
        };
    }

    public bool SyncProgress(int newProgress, int targetValue, int xpReward, DateTimeOffset nowUtc)
    {
        ProgressValue = Math.Max(ProgressValue, Math.Max(0, newProgress));
        TargetValue = Math.Max(1, targetValue);
        UpdatedAtUtc = nowUtc;

        if (!UnlockedAtUtc.HasValue && ProgressValue >= TargetValue)
        {
            UnlockedAtUtc = nowUtc;
            XpAwarded = Math.Max(0, xpReward);
            return true;
        }

        return false;
    }
}

public sealed class DailyChallenge : Entity<Guid>
{
    private DailyChallenge() { }

    public string Code { get; private set; } = string.Empty;
    public string TitleUk { get; private set; } = string.Empty;
    public string TitleEn { get; private set; } = string.Empty;
    public string DescriptionUk { get; private set; } = string.Empty;
    public string DescriptionEn { get; private set; } = string.Empty;
    public string MetricKey { get; private set; } = "daily_xp";
    public int TargetValue { get; private set; } = 30;
    public int XpReward { get; private set; } = 15;
    public int Position { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;

    public static DailyChallenge Create(
        string code,
        string titleUk,
        string titleEn,
        string descriptionUk,
        string descriptionEn,
        string metricKey,
        int targetValue,
        int xpReward,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        Code = code.Trim().ToLowerInvariant(),
        TitleUk = titleUk.Trim(),
        TitleEn = titleEn.Trim(),
        DescriptionUk = descriptionUk.Trim(),
        DescriptionEn = descriptionEn.Trim(),
        MetricKey = metricKey.Trim().ToLowerInvariant(),
        TargetValue = Math.Max(1, targetValue),
        XpReward = Math.Max(0, xpReward),
        Position = Math.Max(1, position),
        IsActive = true
    };
}

public sealed class UserDailyChallenge : Entity<Guid>
{
    private UserDailyChallenge() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public Guid ChallengeId { get; private set; }
    public DateOnly LocalDate { get; private set; }
    public int ProgressValue { get; private set; }
    public int TargetValue { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public int XpAwarded { get; private set; }

    public bool IsCompleted => CompletedAtUtc.HasValue;

    public static UserDailyChallenge Create(
        Guid userId,
        LanguageCode targetLanguage,
        Guid challengeId,
        DateOnly localDate,
        int progressValue,
        int targetValue,
        int xpReward,
        DateTimeOffset nowUtc)
    {
        var clamped = Math.Max(0, progressValue);
        var completed = clamped >= targetValue;
        return new UserDailyChallenge
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TargetLanguage = targetLanguage,
            ChallengeId = challengeId,
            LocalDate = localDate,
            ProgressValue = clamped,
            TargetValue = Math.Max(1, targetValue),
            CompletedAtUtc = completed ? nowUtc : null,
            XpAwarded = completed ? xpReward : 0
        };
    }

    public bool SyncProgress(int newProgress, int targetValue, int xpReward, DateTimeOffset nowUtc)
    {
        ProgressValue = Math.Max(ProgressValue, Math.Max(0, newProgress));
        TargetValue = Math.Max(1, targetValue);
        if (!CompletedAtUtc.HasValue && ProgressValue >= TargetValue)
        {
            CompletedAtUtc = nowUtc;
            XpAwarded = Math.Max(0, xpReward);
            return true;
        }

        return false;
    }
}

public sealed class RewardRuleVersion : Entity<Guid>
{
    private RewardRuleVersion() { }

    public int Version { get; private set; } = 1;
    public int LessonCompletedXp { get; private set; } = 20;
    public int PracticeCompletedXp { get; private set; } = 15;
    public int SrsSessionCompletedXp { get; private set; } = 10;
    public int DailyGoalBonusXp { get; private set; } = 10;
    public string Notes { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static RewardRuleVersion Create(
        int version,
        int lessonXp,
        int practiceXp,
        int srsXp,
        int dailyGoalBonusXp,
        string notes,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        Version = Math.Max(1, version),
        LessonCompletedXp = Math.Max(0, lessonXp),
        PracticeCompletedXp = Math.Max(0, practiceXp),
        SrsSessionCompletedXp = Math.Max(0, srsXp),
        DailyGoalBonusXp = Math.Max(0, dailyGoalBonusXp),
        Notes = (notes ?? string.Empty).Trim(),
        IsActive = true,
        CreatedAtUtc = nowUtc
    };

    public void Deactivate() => IsActive = false;
}

// --- Persistent Adaptive Placement Test (#37 [V04]) ---

public sealed class PlacementAttempt : Entity<Guid>
{
    private readonly List<PlacementAnswer> _answers = [];

    private PlacementAttempt() { }

    public Guid UserId { get; private set; }
    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = "uk";
    public PlacementAttemptStatus Status { get; private set; } = PlacementAttemptStatus.InProgress;
    public int AssessmentRetries { get; private set; }
    public void RetryAssessment() => AssessmentRetries++;

    public bool UsesMixedTest { get; private set; }
    public string CurrentBand { get; private set; } = "A2";
    public int TotalPlannedQuestions { get; private set; } = 8;
    public string? RecommendedLevel { get; private set; }
    public int ScorePercent { get; private set; }
    public int CorrectCount { get; private set; }
    public string? Summary { get; private set; }
    public string StrengthsJson { get; private set; } = "[]";
    public string FocusAreasJson { get; private set; } = "[]";
    public string BreakdownJson { get; private set; } = "[]";
    public DateTimeOffset StartedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<PlacementAnswer> Answers => _answers;

    public static PlacementAttempt Create(
        Guid userId,
        LanguageCode targetLanguage,
        string instructionLocale,
        int totalPlannedQuestions,
        DateTimeOffset nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        TargetLanguage = targetLanguage,
        InstructionLocale = string.Equals(instructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
        Status = PlacementAttemptStatus.InProgress,
        UsesMixedTest = true,
        CurrentBand = "A1",
        TotalPlannedQuestions = Math.Clamp(totalPlannedQuestions, 4, 15),
        StartedAtUtc = nowUtc
    };

    public PlacementAnswer RecordAnswer(
        string questionId,
        string levelBand,
        string skill,
        int selectedOptionIndex,
        bool isCorrect,
        string nextBand,
        DateTimeOffset nowUtc,
        string? responseText = null)
    {
        var answer = PlacementAnswer.Create(Id, questionId, levelBand, skill, selectedOptionIndex, isCorrect, nowUtc, responseText);
        _answers.Add(answer);
        CurrentBand = nextBand;
        return answer;
    }

    public void Complete(
        string recommendedLevel,
        int scorePercent,
        int correctCount,
        string summary,
        string strengthsJson,
        string focusAreasJson,
        string breakdownJson,
        DateTimeOffset nowUtc)
    {
        Status = PlacementAttemptStatus.Completed;
        RecommendedLevel = recommendedLevel;
        ScorePercent = Math.Clamp(scorePercent, 0, 100);
        CorrectCount = Math.Max(0, correctCount);
        Summary = summary;
        StrengthsJson = strengthsJson;
        FocusAreasJson = focusAreasJson;
        BreakdownJson = breakdownJson;
        CompletedAtUtc = nowUtc;
    }

    public void Abandon()
    {
        if (Status == PlacementAttemptStatus.InProgress)
        {
            Status = PlacementAttemptStatus.Abandoned;
        }
    }
}

public sealed class PlacementAnswer : Entity<Guid>
{
    private PlacementAnswer() { }

    public Guid AttemptId { get; private set; }
    public string QuestionId { get; private set; } = string.Empty;
    public string LevelBand { get; private set; } = "A1";
    public string Skill { get; private set; } = "grammar";
    public int SelectedOptionIndex { get; private set; }
    public string? ResponseText { get; private set; }
    public bool IsCorrect { get; private set; }
    public DateTimeOffset AnsweredAtUtc { get; private set; }

    public static PlacementAnswer Create(
        Guid attemptId,
        string questionId,
        string levelBand,
        string skill,
        int selectedOptionIndex,
        bool isCorrect,
        DateTimeOffset nowUtc,
        string? responseText = null) => new()
    {
        Id = Guid.CreateVersion7(),
        AttemptId = attemptId,
        QuestionId = questionId.Trim(),
        LevelBand = levelBand.Trim().ToUpperInvariant(),
        Skill = skill.Trim().ToLowerInvariant(),
        SelectedOptionIndex = selectedOptionIndex,
        ResponseText = responseText,
        IsCorrect = isCorrect,
        AnsweredAtUtc = nowUtc
    };
}
