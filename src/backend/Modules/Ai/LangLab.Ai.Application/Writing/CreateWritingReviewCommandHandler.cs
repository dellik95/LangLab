using System.Text.Json;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Writing.AiWritingReviewRules;

namespace LangLab.Ai.Application.Writing;

public sealed class CreateWritingReviewCommandHandler(
    IAgentRunner agentRunner,
    IWritingReviewRepository repository,
    IClock clock)
{
    private static readonly HashSet<string> SupportedWritingTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "essay", "email", "message", "story"
    };

    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    public async Task<Outcome<WritingReviewDto>> HandleAsync(
        Guid userId,
        CreateWritingReviewRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var sourceText = (request.SourceText ?? string.Empty).Trim();
        var targetLang = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        if (WritingReviewValidator.Validate(sourceText, targetLang) is { } invalid)
            return (DomainFailure)invalid;

        var locale = string.Equals(request.InstructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var levelCode = SupportedLevels.Contains(request.LevelCode?.Trim() ?? string.Empty)
            ? request.LevelCode!.Trim().ToUpperInvariant()
            : "A2";
        var writingType = SupportedWritingTypes.Contains(request.WritingType?.Trim() ?? string.Empty)
            ? request.WritingType!.Trim().ToLowerInvariant()
            : "essay";
        var sourceVersion = Math.Max(1, request.SourceVersion);

        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? $"writing:{userId:N}:{Guid.NewGuid():N}"
            : $"writing:{request.RequestId.Trim()}";
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            requestId = requestId[..AiLimits.RequestIdMaxLength];
        }

        var promptParams = new PromptRenderParameters(
            TargetLanguage: targetLang,
            TargetVariant: "es-ES",
            InstructionLocale: locale,
            LevelScale: "CEFR",
            LevelCode: levelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<WritingCoachAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.WritingCoach,
                RequestId: requestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "LEARNER_WRITING",
                UntrustedUserText: sourceText,
                ExtraPromptMetadata: $"Instruction locale for all explanations: {locale}\nWRITING_TYPE={writingType}\nSOURCE_VERSION={sourceVersion}",
                EstimatedTokens: 1100,
                MaxOutputTokens: 1000),
            schemaValidator: ValidateCoachOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var runResult = (AgentRunResult<WritingCoachAgentOutput>)runOutcome.Value;
        var output = runResult.Output;

        // Strictly validate & anchor UTF-16 spans so invalid ranges can NEVER highlight wrong text (#89)
        var validatedAnnotations = ValidateAndAnchorAnnotations(sourceText, output.Annotations ?? []);

        var nowUtc = clock.UtcNow;
        var entity = WritingReview.Create(
            ownerUserId: userId,
            targetLanguage: targetLang,
            instructionLocale: locale,
            levelCode: levelCode,
            writingType: writingType,
            sourceText: sourceText,
            sourceVersion: sourceVersion,
            correctedText: string.IsNullOrWhiteSpace(output.CorrectedText) ? sourceText : output.CorrectedText.Trim(),
            overallScore: output.OverallScore,
            grammarScore: output.GrammarScore,
            vocabularyScore: output.VocabularyScore,
            coherenceScore: output.CoherenceScore,
            styleScore: output.StyleScore,
            summaryFeedback: output.SummaryFeedback.Trim(),
            annotationsJson: JsonSerializer.Serialize(validatedAnnotations, JsonOptions),
            promptVersion: runResult.PromptVersion,
            model: runResult.Model,
            traceId: runResult.TraceId,
            nowUtc: nowUtc);

        await repository.AddReviewAsync(entity, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(entity);
    }

    private static bool ValidateCoachOutput(WritingCoachAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.SummaryFeedback);
}
