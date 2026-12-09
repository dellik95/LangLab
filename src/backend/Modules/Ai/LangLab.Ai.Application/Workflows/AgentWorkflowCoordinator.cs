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

/// <summary>
/// Multi-step Agent Coordinator (#56 [X07]):
/// Step 1: Retrieves grounded RAG fragments from published lessons + runs AI Tutor explanation.
/// Step 2: Generates targeted practice exercises using the same TraceId and shared token budget.
/// If Step 2 fails or budget is exceeded, returns an explicit PartialSuccess result preserving Step 1 without re-charging it.
/// </summary>
public sealed class AgentWorkflowCoordinator(
    KnowledgeRetrievalService retrievalService,
    CreateConversationCommandHandler createConversationCommand,
            SendMessageCommandHandler sendMessageCommand,
    GenerateExerciseSetCommandHandler exerciseGenerator,
    IKnowledgeRepository repository,
    IClock clock)
{
    private const int DefaultWorkflowBudgetTokens = 3500;

    public async Task<Outcome<ExplainAndPracticeWorkflowResponse>> ExecuteExplainAndPracticeAsync(
        Guid userId,
        bool includePremiumSources,
        ExplainAndPracticeWorkflowRequest request,
        string traceId,
        CancellationToken cancellationToken,
        bool allowGeneration)
    {
        if (string.IsNullOrWhiteSpace(request.TopicQuery) || request.TopicQuery.Trim().Length < 3)
        {
            return (DomainFailure)ValidationFailure.ForField("topicQuery", "Please enter a topic or question (at least 3 characters).");
        }

        var lang = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        var locale = string.Equals(request.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var level = string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant();
        var topic = request.TopicQuery.Trim();

        var sources = await retrievalService.SearchAsync(topic, lang, includePremiumSources, 4, cancellationToken, useVectors: allowGeneration);
        if (!allowGeneration)
        {
            return new ExplainAndPracticeWorkflowResponse(Guid.Empty, traceId, "SearchOnly", 0, 0,
                sources, string.Empty, string.Empty, null, [], null);
        }

        var now = clock.UtcNow;
        var run = AgentWorkflowRun.Start(
            userId,
            requestId: $"wf:{userId:N}:{now.ToUnixTimeMilliseconds()}",
            workflowKind: "explain_and_practice",
            targetLanguage: lang,
            budgetLimitTokens: DefaultWorkflowBudgetTokens,
            traceId: traceId,
            nowUtc: now);
        await repository.AddWorkflowRunAsync(run, cancellationToken);

        var steps = new List<WorkflowStepStatusDto>();
        var totalTokens = 0;

        // Grounded RAG Retrieval (language + active + visibility filtered)


        // STEP 1: Create temporary tutor conversation & get RAG-grounded explanation
        var convOutcome = await createConversationCommand.HandleAsync(
            userId,
            new CreateAiConversationRequest(
                TargetLanguage: lang,
                InstructionLocale: locale,
                LevelCode: level,
                Mode: "grammar",
                Title: topic[..Math.Min(topic.Length, 48)]),
            cancellationToken);

        if (convOutcome.Value is DomainFailure convFail)
        {
            steps.Add(new WorkflowStepStatusDto(1, "tutor", "Failed", 0, convFail.GetMessage()));
            run.Complete("Failed", JsonSerializer.Serialize(steps), 0, clock.UtcNow);
            await repository.SaveChangesAsync(cancellationToken);
            return convFail;
        }

        var conv = (AiConversationSummaryDto)convOutcome.Value!;
        var ragContext = sources.Count > 0
            ? "\n\nGrounded LangLab sources:\n" + string.Join("\n", sources.Take(3).Select(s =>
            {
                var snippet = s.Excerpt.Length > 180 ? s.Excerpt[..180] + "..." : s.Excerpt;
                return $"- [{s.Title}]: {snippet}";
            }))
            : string.Empty;

        var step1Prompt = topic + ragContext;
        if (step1Prompt.Length > 1150)
        {
            step1Prompt = step1Prompt[..1147] + "...";
        }

        var step1Outcome = await sendMessageCommand.HandleAsync(
            userId,
            conv.Id,
            new SendTutorMessageRequest(step1Prompt, $"wf-s1:{traceId}"),
            traceId,
            cancellationToken);

        if (step1Outcome.Value is DomainFailure step1Fail)
        {
            steps.Add(new WorkflowStepStatusDto(1, "tutor", "Failed", 0, step1Fail.GetMessage()));
            run.Complete("Failed", JsonSerializer.Serialize(steps), 0, clock.UtcNow);
            await repository.SaveChangesAsync(cancellationToken);
            return step1Fail;
        }

        var turn = (SendTutorMessageResponse)step1Outcome.Value!;
        var explanationText = turn.AssistantMessage.Explanation ?? string.Empty;
        var step1Tokens = Math.Max(150, (turn.AssistantMessage.Content.Length + explanationText.Length) / 3);
        totalTokens += step1Tokens;
        steps.Add(new WorkflowStepStatusDto(1, "tutor", "Completed", step1Tokens, null));

        // STEP 2: Generate targeted practice exercises within shared budget & TraceId
        ExerciseSetDetailDto? generatedJob = null;
        string? partialFailureNotice = null;
        var finalStatus = "Completed";

        if (cancellationToken.IsCancellationRequested)
        {
            finalStatus = "PartialSuccess";
            partialFailureNotice = "Step 2 cancelled by caller. Step 1 explanation preserved.";
            steps.Add(new WorkflowStepStatusDto(2, "exercise_generator", "Cancelled", 0, partialFailureNotice));
        }
        else if (request.SimulateStep2Failure)
        {
            finalStatus = "PartialSuccess";
            partialFailureNotice = locale == "en"
                ? "Step 2 (exercise generation) failed; Step 1 explanation and lesson references were preserved without extra cost."
                : "Крок 2 (генерація вправ) не вдався; пояснення з Кроку 1 та джерела збережено без повторного списання.";
            steps.Add(new WorkflowStepStatusDto(2, "exercise_generator", "Failed", 0, partialFailureNotice));
        }
        else if (totalTokens >= DefaultWorkflowBudgetTokens)
        {
            finalStatus = "PartialSuccess";
            partialFailureNotice = "Shared workflow token budget reached after Step 1.";
            steps.Add(new WorkflowStepStatusDto(2, "exercise_generator", "SkippedBudget", 0, partialFailureNotice));
        }
        else
        {
            var step2Outcome = await exerciseGenerator.HandleAsync(
                userId,
                new GenerateExerciseSetRequest(
                    Topic: topic,
                    TargetLanguage: lang,
                    InstructionLocale: locale,
                    LevelCode: level,
                    ExerciseType: "MultipleChoice",
                    Count: Math.Clamp(request.ExerciseCount, 2, 5),
                    RequestId: $"wf-s2:{traceId}"),
                traceId,
                cancellationToken);

            if (step2Outcome.Value is DomainFailure step2Fail)
            {
                finalStatus = "PartialSuccess";
                partialFailureNotice = step2Fail.GetMessage();
                steps.Add(new WorkflowStepStatusDto(2, "exercise_generator", "Failed", 0, partialFailureNotice));
            }
            else
            {
                generatedJob = (ExerciseSetDetailDto)step2Outcome.Value!;
                var step2Tokens = Math.Max(180, generatedJob.Exercises.Count * 90);
                totalTokens += step2Tokens;
                steps.Add(new WorkflowStepStatusDto(2, "exercise_generator", "Completed", step2Tokens, null));
            }
        }

        run.Complete(finalStatus, JsonSerializer.Serialize(steps), totalTokens, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return new ExplainAndPracticeWorkflowResponse(
            run.Id,
            traceId,
            finalStatus,
            totalTokens,
            DefaultWorkflowBudgetTokens,
            sources,
            turn.AssistantMessage.Content,
            explanationText,
            generatedJob,
            steps,
            partialFailureNotice);
    }
}
