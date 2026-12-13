using System.Text.Json;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Workflows;

public sealed record ExplainAndPracticeWorkflowRequest(
    string TopicQuery,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    int ExerciseCount = 3,
    bool SimulateStep2Failure = false);
public sealed record WorkflowStepStatusDto(
    int StepNumber,
    string AgentKey,
    string Status,
    int TokensUsed,
    string? ErrorMessage);
public sealed record ExplainAndPracticeWorkflowResponse(
    Guid WorkflowRunId,
    string TraceId,
    string Status,
    int TotalTokensUsed,
    int BudgetLimitTokens,
    IReadOnlyList<KnowledgeSearchHitDto> CitedSources,
    string ExplanationReply,
    string DetailedExplanation,
    ExerciseSetDetailDto? GeneratedExercisesJob,
    IReadOnlyList<WorkflowStepStatusDto> Steps,
    string? PartialFailureNotice);
