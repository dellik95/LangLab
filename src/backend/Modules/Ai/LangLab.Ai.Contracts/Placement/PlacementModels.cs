namespace LangLab.Ai.Contracts;

public sealed record PlacementQuestionDto(
    string Id,
    string LevelBand,
    string Skill,
    string Prompt,
    IReadOnlyList<string> Options);

public sealed record PlacementTestDto(
    string TargetLanguage,
    string InstructionLocale,
    IReadOnlyList<PlacementQuestionDto> Questions);

public sealed record PlacementAnswerSubmission(
    string QuestionId,
    int SelectedOptionIndex);

public sealed record EvaluatePlacementRequest(
    string TargetLanguage = "es",
    string InstructionLocale = "uk",
    IReadOnlyList<PlacementAnswerSubmission>? Answers = null,
    string? SelfNote = null);

public sealed record PlacementLevelBreakdownDto(
    string LevelCode,
    int Correct,
    int Total);

public sealed record PlacementEvaluationResultDto(
    string RecommendedLevel,
    int ScorePercent,
    int CorrectCount,
    int TotalQuestions,
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas,
    IReadOnlyList<PlacementLevelBreakdownDto> Breakdown,
    string Model,
    string TraceId,
    bool UsedAiEvaluation);
