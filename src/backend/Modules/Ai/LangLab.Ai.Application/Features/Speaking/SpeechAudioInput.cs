using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Speaking;

internal sealed record SpeechAudioInput(byte[]? Bytes, string? MimeType)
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

    internal static Outcome<SpeechAudioInput> Decode(CreateSpeechAttemptRequest request)
    {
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
                // Base64 encodes each group of three bytes with four characters, including padding.
                const int bytesPerGroup = 3;
                const int charsPerGroup = 4;
                const int maxEncodedLength = (AiLimits.SpeechMaxAudioBytes + bytesPerGroup - 1) / bytesPerGroup * charsPerGroup;
                if (rawB64.Length > maxEncodedLength && rawB64.Count(c => !char.IsWhiteSpace(c)) > maxEncodedLength)
                    return TooLarge();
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

            if (audioBytes.Length > AiLimits.SpeechMaxAudioBytes) return TooLarge();
        }
        return new SpeechAudioInput(audioBytes, normalizedMime);
    }

    private static DomainFailure TooLarge() =>
        (DomainFailure)ValidationFailure.ForField(
            "audioBase64",
            $"Audio recording exceeds the maximum allowed size ({AiLimits.SpeechMaxAudioBytes / (1024 * 1024)} MB).",
            AiErrorCodes.SpeechAudioTooLarge);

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
