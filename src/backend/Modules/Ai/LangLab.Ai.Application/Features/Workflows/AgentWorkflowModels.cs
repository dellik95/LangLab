using System.Text.Json;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Knowledge.Contracts;

namespace LangLab.Ai.Application.Features.Workflows;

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
