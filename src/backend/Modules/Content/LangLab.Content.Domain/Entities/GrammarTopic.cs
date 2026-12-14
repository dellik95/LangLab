using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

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
