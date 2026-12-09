using System.Text.Json;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using static LangLab.Ai.Application.Speaking.SpeechAttemptMapping;

namespace LangLab.Ai.Application.Speaking;

public sealed class CreateSpeakingAttemptCommandHandler(
    IAgentRunner agentRunner,
    ISpeechAttemptRepository repository,
    IClock clock,
    ILanguageRegistryReader? languageRegistry = null)
{
    private static readonly HashSet<string> AllowedAudioMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/webm",
        "audio/ogg",
        "audio/mp4",
        "audio/mpeg",
        "audio/wav",
        "audio/x-wav"
    };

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

        var hasAudioInput = !string.IsNullOrWhiteSpace(request.AudioBase64);
        var hasTextFallback = !string.IsNullOrWhiteSpace(request.SpokenTranscriptHint);

        if (!hasAudioInput && !hasTextFallback)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "audio",
                "Please record audio or enter a text practice attempt.",
                AiErrorCodes.TextRequired);
        }

        // GDPR explicit consent check for voice recording (#90, #117)
        if (hasAudioInput && !request.ConsentGranted)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "consentGranted",
                "Explicit voice processing consent is required before uploading audio.",
                AiErrorCodes.SpeechConsentRequired);
        }

        byte[]? audioBytes = null;
        string? normalizedMime = null;

        if (hasAudioInput)
        {
            normalizedMime = NormalizeMimeType(request.AudioContentType);
            if (normalizedMime is null || !AllowedAudioMimeTypes.Contains(normalizedMime))
            {
                return (DomainFailure)ValidationFailure.ForField(
                    "audioContentType",
                    $"Unsupported audio format '{request.AudioContentType}'. Allowed: audio/webm, audio/ogg, audio/mp4, audio/mpeg, audio/wav.",
                    AiErrorCodes.SpeechAudioInvalidFormat);
            }

            try
            {
                var rawB64 = request.AudioBase64!.Trim();
                var commaIdx = rawB64.IndexOf(',');
                if (commaIdx >= 0)
                {
                    rawB64 = rawB64[(commaIdx + 1)..];
                }
                audioBytes = Convert.FromBase64String(rawB64);
            }
            catch (FormatException)
            {
                return (DomainFailure)ValidationFailure.ForField(
                    "audioBase64",
                    "Audio payload is not valid base64.",
                    AiErrorCodes.SpeechAudioInvalidFormat);
            }

            if (audioBytes.Length == 0)
            {
                return (DomainFailure)ValidationFailure.ForField(
                    "audioBase64",
                    "Audio recording cannot be empty.",
                    AiErrorCodes.SpeechAudioInvalidFormat);
            }

            if (audioBytes.Length > AiLimits.SpeechMaxAudioBytes)
            {
                return (DomainFailure)ValidationFailure.ForField(
                    "audioBase64",
                    $"Audio recording exceeds the maximum allowed size ({AiLimits.SpeechMaxAudioBytes / (1024 * 1024)} MB).",
                    AiErrorCodes.SpeechAudioTooLarge);
            }
        }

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
        var spokenText = !string.IsNullOrWhiteSpace(request.SpokenTranscriptHint)
            ? request.SpokenTranscriptHint.Trim()
            : expectedText;

        var requestId = $"speaking:{userId:N}:{nowUtc.ToUnixTimeMilliseconds()}";
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            requestId = requestId[..AiLimits.RequestIdMaxLength];
        }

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
                UntrustedUserText: spokenText,
                ExtraPromptMetadata: $"Instruction locale for all explanations: {locale}\nEXPECTED_TEXT={expectedText}\nHAS_AUDIO={hasAudioInput}\nAUDIO_BYTES={audioBytes?.Length ?? 0}",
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
            transcript: string.IsNullOrWhiteSpace(output.Transcript) ? spokenText : output.Transcript,
            overallScore: output.OverallScore,
            accuracyScore: output.AccuracyScore,
            fluencyScore: output.FluencyScore,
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

    private static string? NormalizeMimeType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        var semicolon = trimmed.IndexOf(';');
        return (semicolon >= 0 ? trimmed[..semicolon] : trimmed).Trim().ToLowerInvariant();
    }
}
