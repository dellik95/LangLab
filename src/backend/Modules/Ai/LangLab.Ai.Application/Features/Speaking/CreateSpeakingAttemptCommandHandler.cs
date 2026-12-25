using System.Text.Json;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using static LangLab.Ai.Application.Features.Speaking.SpeechAttemptMapping;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class CreateSpeakingAttemptCommandHandler(
    IAgentRunner agentRunner,
    ISpeechAttemptRepository repository,
    IClock clock,
    ISpeechAnalyzer analyzer,
    ILanguageRegistryReader? languageRegistry = null)
{
    public async Task<Outcome<SpeechAttemptDto>> HandleAsync(
        Guid userId,
        CreateSpeechAttemptRequest request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var expectedText = (request.ExpectedText ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(expectedText))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "expectedText",
                "Expected target phrase is required.",
                AiErrorCodes.TextRequired);
        }

        if (expectedText.Length > 500)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "expectedText",
                "Expected target phrase must not exceed 500 characters.",
                AiErrorCodes.TextTooLong);
        }

        var decoded = SpeechAudioInput.Decode(request);
        if (decoded.Value is DomainFailure invalid) return invalid;
        var (audioBytes, normalizedMime) = (SpeechAudioInput)decoded.Value;

        var targetLang = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        var langProfile = languageRegistry is not null
            ? await languageRegistry.FindActiveByCodeAsync(targetLang, cancellationToken)
            : null;

        if (langProfile is null && !string.Equals(targetLang, "es", StringComparison.OrdinalIgnoreCase))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        var targetVariant = langProfile?.SttLocale ?? langProfile?.DefaultVariant ?? "es-ES";
        var levelScale = langProfile?.LevelScale ?? "CEFR";

        var locale = string.Equals(request.InstructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var levelCode = (request.LevelCode ?? "A1").Trim().ToUpperInvariant();
        if (levelCode is not ("A1" or "A2" or "B1" or "B2" or "C1" or "C2"))
        {
            levelCode = "A1";
        }

        var nowUtc = clock.UtcNow;
        SpeechAnalysis? analysis = null;
        if (audioBytes is not null)
        {
            var recognition = await analyzer.AnalyzeAsync(audioBytes, targetLang, expectedText, cancellationToken);
            if (recognition.Value is DomainFailure error) return error;
            analysis = (SpeechAnalysis)recognition.Value;
        }

        var spokenText = analysis?.Transcript ?? request.SpokenTranscriptHint!.Trim();
        if (spokenText.Length > AiLimits.SpeechTranscriptMaxLength)
            return (DomainFailure)ValidationFailure.ForField("spokenTranscriptHint", "Transcript is too long.", AiErrorCodes.TextTooLong);

        var requestId = $"speaking:{Guid.NewGuid():N}";
        var promptParams = new PromptRenderParameters(
            TargetLanguage: targetLang,
            TargetVariant: targetVariant,
            InstructionLocale: locale,
            LevelScale: levelScale,
            LevelCode: levelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<SpeakingCoachAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.SpeakingCoach,
                RequestId: requestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "LEARNER_SPOKEN_TRANSCRIPT",
                UntrustedUserText: JsonSerializer.Serialize(new { expectedText, transcript = spokenText }, JsonOptions),
                ExtraPromptMetadata: $"Reply in {locale}. Compare the transcript with expectedText in the input JSON. " +
                    "Give text-based practice suggestions only. Never claim to hear sounds, assess accent or assign scores.",
                EstimatedTokens: 800,
                MaxOutputTokens: 700),
            schemaValidator: ValidateSpeakingOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var runResult = (AgentRunResult<SpeakingCoachAgentOutput>)runOutcome.Value;
        var output = runResult.Output;

        var attempt = SpeechAttempt.Create(
            ownerUserId: userId,
            targetLanguage: targetLang,
            instructionLocale: locale,
            levelCode: levelCode,
            promptId: request.PromptId ?? "custom",
            expectedText: expectedText,
            audioContentType: normalizedMime,
            audioData: audioBytes,
            consentAtUtc: nowUtc,
            transcript: spokenText,
            overallScore: analysis?.Overall ?? 0,
            accuracyScore: analysis?.Accuracy ?? 0,
            fluencyScore: analysis?.Fluency,
            summaryFeedback: output.SummaryFeedback,
            feedbackJson: JsonSerializer.Serialize(output.FeedbackItems ?? [], JsonOptions),
            promptVersion: runResult.PromptVersion,
            model: runResult.Model,
            traceId: runResult.TraceId,
            nowUtc: nowUtc);

        await repository.AddAttemptAsync(attempt, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(attempt, nowUtc);
    }

    private static bool ValidateSpeakingOutput(SpeakingCoachAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.SummaryFeedback);
}
