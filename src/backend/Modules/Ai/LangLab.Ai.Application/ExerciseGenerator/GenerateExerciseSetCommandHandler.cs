using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.ExerciseGenerator;

public sealed class GenerateExerciseSetCommandHandler(
    IAgentRunner agentRunner,
    IExerciseGeneratorRepository repository,
    IClock clock)
{
    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    private static readonly HashSet<string> SupportedTargetLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "es"
    };

    private static readonly HashSet<string> SupportedRequestTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mixed",
        "MultipleChoice",
        "FillInBlank",
        "TrueFalse",
        "Translation",
        "WordOrder"
    };

    public async Task<Outcome<ExerciseSetDetailDto>> HandleAsync(
        Guid userId,
        GenerateExerciseSetRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var topic = (request.Topic ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(topic))
        {
            return (DomainFailure)ValidationFailure.ForField("topic", "Topic is required.", AiErrorCodes.TextRequired);
        }

        if (topic.Length > AiLimits.ExerciseTopicMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "topic",
                $"Topic must not exceed {AiLimits.ExerciseTopicMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }

        var count = request.Count;
        if (count < AiLimits.ExerciseMinCount || count > AiLimits.ExerciseMaxCount)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "count",
                $"Count must be between {AiLimits.ExerciseMinCount} and {AiLimits.ExerciseMaxCount}.");
        }

        var targetLang = string.IsNullOrWhiteSpace(request.TargetLanguage)
            ? "es"
            : request.TargetLanguage.Trim().ToLowerInvariant();
        if (!SupportedTargetLanguages.Contains(targetLang))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        var instructionLocale = string.Equals(request.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : "uk";

        var levelCode = string.IsNullOrWhiteSpace(request.LevelCode)
            ? "A2"
            : request.LevelCode.Trim().ToUpperInvariant();
        if (!SupportedLevels.Contains(levelCode))
        {
            return (DomainFailure)ValidationFailure.ForField("levelCode", $"Unsupported CEFR level '{levelCode}'.");
        }

        var requestedType = string.IsNullOrWhiteSpace(request.ExerciseType)
            ? "Mixed"
            : CanonicalizeTypeName(request.ExerciseType.Trim());
        if (!SupportedRequestTypes.Contains(requestedType))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "exerciseType",
                $"Unsupported exercise type '{request.ExerciseType}'.");
        }

        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? Guid.NewGuid().ToString("N")
            : request.RequestId.Trim();
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("requestId", "Request id is too long.");
        }

        Outcome<ExerciseSetDetailDto> Replay(GenerationJob? existing)
        {
            if (existing is null || existing.Topic != topic || existing.RequestedCount != count ||
                existing.LevelCode != levelCode || existing.TargetLanguage != targetLang ||
                existing.InstructionLocale != instructionLocale || existing.ExerciseType != requestedType)
                return (DomainFailure)new ConflictFailure(AiErrorCodes.RequestConflict, "This request id has different inputs.");

            if (existing.Status == GenerationJobStatus.Completed) return MapDetail(existing);
            return (DomainFailure)new ConflictFailure(AiErrorCodes.GenerationExists,
                $"Generation is {existing.Status}. Use a new request id for a new attempt.");
        }

        var existingJob = await repository.FindJobByRequestIdAsync(userId, requestId, cancellationToken);
        if (existingJob is not null)
        {
            return Replay(existingJob);
        }

        var nowUtc = clock.UtcNow;
        var job = GenerationJob.Create(
            userId,
            requestId,
            targetLang,
            instructionLocale,
            levelCode,
            topic,
            requestedType,
            count,
            nowUtc);

        if (!await repository.TryCreateJobAsync(job, cancellationToken))
            return Replay(await repository.FindJobByRequestIdAsync(userId, requestId, cancellationToken));

        var promptParams = new PromptRenderParameters(
            TargetLanguage: targetLang,
            TargetVariant: "es-ES",
            InstructionLocale: instructionLocale,
            LevelScale: "CEFR",
            LevelCode: levelCode);

        var metadata = $"""
            Requested exercise count: {count}
            Requested exercise type: {requestedType}
            Target language: {targetLang}
            Instruction locale for all explanations: {instructionLocale}
            Student CEFR level: {levelCode}
            """;

        var runOutcome = await agentRunner.RunStructuredAsync<ExerciseGeneratorAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.ExerciseGenerator,
                RequestId: $"exgen:{job.Id:N}",
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "EXERCISE_TOPIC",
                UntrustedUserText: topic,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: AiLimits.GenerationPromptTokens + (count * AiLimits.GenerationTokensPerExercise),
                MaxOutputTokens: AiLimits.GenerationMaxOutputTokens),
            schemaValidator: output => ValidateGeneratedSet(output, count, requestedType),
            cancellationToken);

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

            await repository.SaveChangesAsync(CancellationToken.None);
            return failure;
        }

        var runResult = (AgentRunResult<ExerciseGeneratorAgentOutput>)runOutcome.Value;
        var attribution = $"ai:{AiAgentKeys.ExerciseGenerator}:{runResult.PromptVersion}";

        var validatedEntities = new List<GeneratedExercise>(count);
        for (var i = 0; i < runResult.Output.Exercises.Count; i++)
        {
            var item = runResult.Output.Exercises[i];
            if (!TryNormalizeExercise(job.Id, i + 1, topic, item, attribution, out var entity))
            {
                job.MarkValidationFailed(
                    AiErrorCodes.SchemaValidationFailed,
                    runResult.PromptVersion,
                    runResult.Model,
                    runResult.TraceId,
                    clock.UtcNow);
                await repository.SaveChangesAsync(CancellationToken.None);
                return (DomainFailure)new UnexpectedFailure(
                    AiErrorCodes.SchemaValidationFailed,
                    instructionLocale == "uk"
                        ? "AI згенерував некоректне завдання. Набір відхилено — спробуйте ще раз."
                        : "AI generated an invalid exercise item. The set was rejected — please try again.");
            }

            validatedEntities.Add(entity);
        }

        foreach (var ex in validatedEntities)
        {
            job.AddExercise(ex);
        }

        await repository.AddExercisesAsync(validatedEntities, cancellationToken);
        job.MarkCompleted(runResult.PromptVersion, runResult.Model, runResult.TraceId, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDetail(job);
    }
}
