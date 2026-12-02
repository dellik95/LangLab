using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.ExerciseGenerator;

public sealed record GeneratedExerciseItemOutput(
    string ExerciseType,
    string Difficulty,
    string Prompt,
    string? Hint,
    string Explanation,
    IReadOnlyList<string>? Options = null,
    int? CorrectIndex = null,
    string? Sentence = null,
    IReadOnlyList<IReadOnlyList<string>>? AcceptedBlanks = null,
    string? Statement = null,
    bool? CorrectBool = null,
    string? SourceText = null,
    string? Direction = null,
    IReadOnlyList<string>? AcceptedTranslations = null,
    IReadOnlyList<string>? OrderedTokens = null,
    IReadOnlyList<string>? ShuffledTokens = null);

public sealed record ExerciseGeneratorAgentOutput(
    IReadOnlyList<GeneratedExerciseItemOutput> Exercises);

public sealed class ExerciseGeneratorHandler(
    IAgentRunner agentRunner,
    IExerciseGeneratorRepository repository,
    IPrivatePracticeSessionLauncher sessionLauncher,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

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

    public async Task<IReadOnlyList<ExerciseSetSummaryDto>> ListSetsAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var jobs = await repository.GetUserJobsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return jobs.Select(MapSummary).ToArray();
    }

    public async Task<Outcome<ExerciseSetDetailDto>> GetSetAsync(
        Guid userId,
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        var job = await repository.FindJobByIdAsync(jobId, includeExercises: true, cancellationToken);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ExerciseSetNotFound, "Exercise set not found.");
        }

        if (job.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ExerciseSetForbidden, "You do not have access to this exercise set.");
        }

        return MapDetail(job);
    }

    public async Task<Outcome<ExerciseSetDetailDto>> GenerateSetAsync(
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
            requestId = requestId[..AiLimits.RequestIdMaxLength];
        }

        // Idempotent replay by (UserId, RequestId)
        var existingJob = await repository.FindJobByRequestIdAsync(userId, requestId, cancellationToken);
        if (existingJob is not null && existingJob.Status == GenerationJobStatus.Completed)
        {
            return MapDetail(existingJob);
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

        await repository.AddJobAsync(job, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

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
                RequestId: $"exgen:{requestId}",
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "EXERCISE_TOPIC",
                UntrustedUserText: topic,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: 1200 + (count * 250),
                MaxOutputTokens: 2000),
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

    public async Task<Outcome<StartExerciseSetResponse>> StartPrivateSessionAsync(
        Guid userId,
        Guid jobId,
        string? startRequestKey,
        CancellationToken cancellationToken = default)
    {
        var job = await repository.FindJobByIdAsync(jobId, includeExercises: true, cancellationToken);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ExerciseSetNotFound, "Exercise set not found.");
        }

        if (job.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ExerciseSetForbidden, "You do not have access to this exercise set.");
        }

        if (job.Status != GenerationJobStatus.Completed || job.Exercises.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "jobId",
                "Only validated and completed exercise sets can start a practice session.",
                AiErrorCodes.ExerciseSetInvalidState);
        }

        // Idempotency: repeated start for the same job or same startRequestKey returns the exact same session (#41)
        if (job.StartedSessionId.HasValue &&
            (string.IsNullOrWhiteSpace(startRequestKey) ||
             string.Equals(job.StartRequestKey, startRequestKey.Trim(), StringComparison.Ordinal)))
        {
            return new StartExerciseSetResponse(
                job.Id,
                job.StartedSessionId.Value,
                job.Exercises.Count,
                ReusedExistingSession: true);
        }

        var ordered = job.Exercises.OrderBy(e => e.Position).ToArray();
        var specs = ordered.Select(e => new PrivateExerciseItemSpec(
            e.Id,
            job.TargetLanguage,
            job.InstructionLocale,
            job.LevelCode,
            e.ExerciseType,
            e.Difficulty,
            e.AccentPolicy,
            e.Direction,
            e.Topic,
            e.Prompt,
            e.Hint,
            e.Explanation,
            e.PayloadJson,
            e.AnswerKeyJson)).ToArray();

        var sessionId = await sessionLauncher.StartPrivateSessionAsync(
            new StartPrivatePracticeSessionCommand(
                userId,
                job.TargetLanguage,
                Mode: "ai-personal",
                specs),
            cancellationToken);

        job.RecordStartedSession(sessionId, startRequestKey);
        await repository.SaveChangesAsync(cancellationToken);

        return new StartExerciseSetResponse(
            job.Id,
            sessionId,
            ordered.Length,
            ReusedExistingSession: false);
    }

    public async Task<Outcome<ExerciseSetDetailDto>> SubmitForEditorialReviewAsync(
        Guid userId,
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        var job = await repository.FindJobByIdAsync(jobId, includeExercises: true, cancellationToken);
        if (job is null)
        {
            return (DomainFailure)new NotFoundFailure(AiErrorCodes.ExerciseSetNotFound, "Exercise set not found.");
        }

        if (job.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(AiErrorCodes.ExerciseSetForbidden, "You do not have access to this exercise set.");
        }

        if (job.Status != GenerationJobStatus.Completed || job.Exercises.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "jobId",
                "Only validated exercise sets can be submitted for editorial review.",
                AiErrorCodes.ExerciseSetInvalidState);
        }

        foreach (var ex in job.Exercises)
        {
            ex.SubmitForEditorialReview();
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapDetail(job);
    }

    public static bool ValidateGeneratedSet(ExerciseGeneratorAgentOutput output, int expectedCount, string requestedType)
    {
        if (output.Exercises is null || output.Exercises.Count != expectedCount)
        {
            return false;
        }

        var enforceSingleType = !string.Equals(requestedType, "Mixed", StringComparison.OrdinalIgnoreCase);

        foreach (var item in output.Exercises)
        {
            var canonicalType = CanonicalizeTypeName(item.ExerciseType ?? string.Empty);
            if (enforceSingleType && !string.Equals(canonicalType, requestedType, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!TryNormalizeExercise(Guid.Empty, 1, "topic", item, "ai:check", out _))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryNormalizeExercise(
        Guid jobId,
        int position,
        string fallbackTopic,
        GeneratedExerciseItemOutput item,
        string attribution,
        out GeneratedExercise entity)
    {
        entity = null!;

        if (string.IsNullOrWhiteSpace(item.Prompt) || string.IsNullOrWhiteSpace(item.Explanation))
        {
            return false;
        }

        var canonicalType = CanonicalizeTypeName(item.ExerciseType ?? string.Empty);
        var difficulty = NormalizeDifficulty(item.Difficulty);
        string payloadJson;
        string answerKeyJson;
        string? direction = null;

        switch (canonicalType)
        {
            case "MultipleChoice":
                {
                    var options = item.Options?
                        .Select(o => o?.Trim() ?? string.Empty)
                        .Where(o => o.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray() ?? [];
                    if (options.Length < 3 || options.Length > 5 ||
                        item.CorrectIndex is null ||
                        item.CorrectIndex < 0 ||
                        item.CorrectIndex >= options.Length)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { options }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(
                        new { correctIndex = item.CorrectIndex.Value, correctText = options[item.CorrectIndex.Value] },
                        JsonOptions);
                    break;
                }

            case "FillInBlank":
                {
                    var sentence = item.Sentence?.Trim() ?? string.Empty;
                    var blanks = item.AcceptedBlanks?
                        .Select(slot => slot
                            .Select(v => v?.Trim() ?? string.Empty)
                            .Where(v => v.Length > 0)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray())
                        .Where(slot => slot.Length > 0)
                        .ToArray() ?? [];

                    if (string.IsNullOrWhiteSpace(sentence) || blanks.Length == 0)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { sentence, blankCount = blanks.Length }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { acceptedAnswers = blanks }, JsonOptions);
                    break;
                }

            case "TrueFalse":
                {
                    var statement = item.Statement?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(statement) || item.CorrectBool is null)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { statement }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { correct = item.CorrectBool.Value }, JsonOptions);
                    break;
                }

            case "Translation":
                {
                    var sourceText = item.SourceText?.Trim() ?? string.Empty;
                    var accepted = item.AcceptedTranslations?
                        .Select(a => a?.Trim() ?? string.Empty)
                        .Where(a => a.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray() ?? [];

                    if (string.IsNullOrWhiteSpace(sourceText) || accepted.Length == 0)
                    {
                        return false;
                    }

                    direction = string.Equals(item.Direction, "TargetToInstruction", StringComparison.OrdinalIgnoreCase)
                        ? "TargetToInstruction"
                        : "InstructionToTarget";

                    payloadJson = JsonSerializer.Serialize(new { sourceText, direction }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { acceptedAnswers = accepted }, JsonOptions);
                    break;
                }

            case "WordOrder":
                {
                    var orderedTokens = item.OrderedTokens?
                        .Select(t => t?.Trim() ?? string.Empty)
                        .Where(t => t.Length > 0)
                        .ToArray() ?? [];

                    if (orderedTokens.Length < 2)
                    {
                        return false;
                    }

                    var shuffled = item.ShuffledTokens?
                        .Select(t => t?.Trim() ?? string.Empty)
                        .Where(t => t.Length > 0)
                        .ToArray();

                    if (shuffled is null || shuffled.Length != orderedTokens.Length ||
                        !orderedTokens.OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                            .SequenceEqual(shuffled.OrderBy(t => t, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
                    {
                        // Deterministic non-trivial shuffle if LLM omitted or misaligned tokens
                        shuffled = orderedTokens.Reverse().ToArray();
                    }

                    payloadJson = JsonSerializer.Serialize(new { tokens = shuffled }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { orderedTokens }, JsonOptions);
                    break;
                }

            default:
                return false;
        }

        entity = GeneratedExercise.Create(
            jobId,
            position,
            canonicalType,
            difficulty,
            accentPolicy: "Lenient",
            direction,
            fallbackTopic,
            item.Prompt,
            item.Hint,
            item.Explanation,
            payloadJson,
            answerKeyJson,
            attribution);
        return true;
    }

    private static string CanonicalizeTypeName(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "mixed" => "Mixed",
            "multiplechoice" or "multiple_choice" or "mcq" => "MultipleChoice",
            "fillinblank" or "fill_in_blank" or "fib" => "FillInBlank",
            "truefalse" or "true_false" or "tf" => "TrueFalse",
            "translation" => "Translation",
            "wordorder" or "word_order" => "WordOrder",
            _ => raw.Trim()
        };

    private static string NormalizeDifficulty(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "easy" => "Easy",
            "hard" => "Hard",
            _ => "Medium"
        };

    private static ExerciseSetSummaryDto MapSummary(GenerationJob j) =>
        new(
            j.Id,
            j.TargetLanguage,
            j.InstructionLocale,
            j.LevelCode,
            j.Topic,
            j.ExerciseType,
            j.RequestedCount,
            j.Exercises.Count,
            j.Status.ToString(),
            j.StartedSessionId,
            j.PromptVersion,
            j.Model,
            j.TraceId,
            j.CreatedAtUtc);

    private static ExerciseSetDetailDto MapDetail(GenerationJob j)
    {
        var previews = j.Exercises
            .OrderBy(e => e.Position)
            .Select(e =>
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(e.PayloadJson) ? "{}" : e.PayloadJson);
                return new GeneratedExercisePreviewDto(
                    e.Id,
                    e.Position,
                    e.ExerciseType,
                    e.Difficulty,
                    e.AccentPolicy,
                    e.Topic,
                    e.Prompt,
                    !string.IsNullOrWhiteSpace(e.Hint),
                    doc.RootElement.Clone(),
                    e.AiAuthorAttribution,
                    e.ReviewStatus.ToString());
            })
            .ToArray();

        return new ExerciseSetDetailDto(MapSummary(j), previews);
    }
}
