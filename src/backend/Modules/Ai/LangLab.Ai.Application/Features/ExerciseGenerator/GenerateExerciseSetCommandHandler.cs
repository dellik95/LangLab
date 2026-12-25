using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed class GenerateExerciseSetCommandHandler(
    IAgentRunner agentRunner,
    IExerciseGeneratorRepository repository,
    IClock clock)
{
    public async Task<Outcome<ExerciseSetDetailDto>> HandleAsync(
        Guid userId,
        GenerateExerciseSetRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var normalized = ExerciseGenerationRequest.Normalize(request);
        if (normalized.Value is DomainFailure invalid) return invalid;
        var input = (ExerciseGenerationRequest)normalized.Value;
        var existingJob = await repository.FindJobByRequestIdAsync(userId, input.RequestId, cancellationToken);
        if (existingJob is not null) return input.Replay(existingJob);

        var job = input.Start(userId, clock.UtcNow);
        if (!await repository.TryCreateJobAsync(job, cancellationToken))
            return input.Replay(await repository.FindJobByRequestIdAsync(userId, input.RequestId, cancellationToken));

        var runOutcome = await GenerateAsync(userId, job, traceId, cancellationToken);
        if (runOutcome.Value is DomainFailure failure)
        {
            var failureCode = failure.GetCode();
            if (failureCode == AiErrorCodes.SchemaValidationFailed)
            {
                job.MarkValidationFailed(failureCode, null, null, traceId, clock.UtcNow);
            }
            else
            {
                job.MarkFailed(failureCode, traceId, clock.UtcNow);
            }

            if (!await repository.TryFinishJobAsync(job, CancellationToken.None))
                return input.Replay(await repository.FindJobByRequestIdAsync(userId, input.RequestId, cancellationToken));
            return failure;
        }

        var runResult = (AgentRunResult<ExerciseGeneratorAgentOutput>)runOutcome.Value;
        var valid = ExerciseSetCompletion.TryComplete(job, runResult.Output, runResult.PromptVersion,
            runResult.Model, runResult.TraceId, clock.UtcNow);
        if (!await repository.TryFinishJobAsync(job, cancellationToken))
            return input.Replay(await repository.FindJobByRequestIdAsync(userId, input.RequestId, cancellationToken));

        if (!valid)
            return (DomainFailure)new UnexpectedFailure(AiErrorCodes.SchemaValidationFailed, job.InstructionLocale == "uk"
                ? "AI згенерував некоректне завдання. Набір відхилено — спробуйте ще раз."
                : "AI generated an invalid exercise item. The set was rejected — please try again.");
        return MapDetail(job);
    }

    private Task<Outcome<AgentRunResult<ExerciseGeneratorAgentOutput>>> GenerateAsync(
        Guid userId, GenerationJob job, string traceId, CancellationToken cancellationToken)
    {
        var promptParams = new PromptRenderParameters(
            TargetLanguage: job.TargetLanguage,
            TargetVariant: "es-ES",
            InstructionLocale: job.InstructionLocale,
            LevelScale: "CEFR",
            LevelCode: job.LevelCode);

        var metadata = $"""
            Requested exercise count: {job.RequestedCount}
            Requested exercise type: {job.ExerciseType}
            Target language: {job.TargetLanguage}
            Instruction locale for all explanations: {job.InstructionLocale}
            Student CEFR level: {job.LevelCode}
            """;

        return agentRunner.RunStructuredAsync<ExerciseGeneratorAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.ExerciseGenerator,
                RequestId: job.AgentRequestId(),
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "EXERCISE_TOPIC",
                UntrustedUserText: job.Topic,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: AiLimits.GenerationPromptTokens + (job.RequestedCount * AiLimits.GenerationTokensPerExercise),
                MaxOutputTokens: AiLimits.GenerationMaxOutputTokens),
            schemaValidator: output => ValidateGeneratedSet(output, job.RequestedCount, job.ExerciseType),
            cancellationToken);
    }
}
