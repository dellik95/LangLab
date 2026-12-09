using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Application.Speech;

public interface ISpeechAudioProvider
{
    Task<byte[]> GenerateAsync(SpeechOptions options, string locale, string voice, string text, CancellationToken ct);
}

public enum SpeechProviderKind
{
    Disabled = 0,
    OpenAiCompatible = 1,
    AzureSpeech = 2
}

public sealed class SpeechOptions
{
    public const string SectionName = "Speech";
    public const int MaxInputLength = 400;
    public const string DefaultPiperSpanishVoice = "es_ES-davefx-medium";
    public const string SecondaryPiperSpanishVoice = "es_ES-sharvard-medium";
    public const string DefaultAzureSpanishVoice = "es-ES-ElviraNeural";
    public const string SecondaryAzureSpanishVoice = "es-ES-AlvaroNeural";

    public SpeechProviderKind Provider { get; set; } = SpeechProviderKind.Disabled;
    public string? Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string? AzureRegion { get; set; }
    public string? AzureKey { get; set; }
    public string DefaultSpanishVoice { get; set; } = DefaultPiperSpanishVoice;
}

public sealed record SpeechVoiceOptionDto(string Id, string Label, string Language);

public sealed record SpeechVoicesResponseDto(
    bool Enabled,
    string Provider,
    string DefaultVoice,
    IReadOnlyList<SpeechVoiceOptionDto> Voices);

public sealed record SynthesizeSpeechRequest(
    string Text,
    string? Language = null,
    string? Voice = null)
{
    public bool HasText() => !string.IsNullOrWhiteSpace(Text);
}

public sealed record SpeechPrewarmResultDto(
    int TotalTexts,
    int AlreadyCached,
    int Synthesized,
    int Failed);

/// <summary>
/// Resolves private, content-addressed MP3s and signs a fresh playback URL.
/// </summary>
public sealed class SpeechSynthesisService(
    ISpeechAudioProvider audioProvider,
    IOptions<SpeechOptions> options,
    ISpeechAvailabilityCache cache,
    ISpeechAudioCacheStore persistentStore,
    ISpeechBlobStore blobs,
    ILanguageRegistryReader languageRegistry,
    ISpeechCatalogReader catalog)
{
    private const string AudioMpegContentType = "audio/mpeg";
    private static readonly SpeechVoiceOptionDto[] PiperSpanishVoices =
    [
        new(SpeechOptions.DefaultPiperSpanishVoice, "Español · DaveFX (Neural)", "es-ES"),
        new(SpeechOptions.SecondaryPiperSpanishVoice, "Español · Sharvard (Neural)", "es-ES")
    ];

    private static readonly SpeechVoiceOptionDto[] AzureSpanishVoices =
    [
        new(SpeechOptions.DefaultAzureSpanishVoice, "Español · Elvira (Neural)", "es-ES"),
        new(SpeechOptions.SecondaryAzureSpanishVoice, "Español · Álvaro (Neural)", "es-ES")
    ];

    public async Task<SpeechVoicesResponseDto> GetVoicesAsync(
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        var enabled = IsConfigured(opts);
        var activeLanguages = await languageRegistry.GetActiveLanguagesAsync(cancellationToken);

        var normalizedLang = string.IsNullOrWhiteSpace(language)
            ? null
            : LanguageNormalization.Normalize(language);
        var voices = new List<SpeechVoiceOptionDto>();

        if (opts.Provider == SpeechProviderKind.OpenAiCompatible)
        {
            if (string.IsNullOrWhiteSpace(normalizedLang) || normalizedLang == "es")
            {
                voices.AddRange(PiperSpanishVoices);
            }
        }
        else if (opts.Provider == SpeechProviderKind.AzureSpeech)
        {
            if (string.IsNullOrWhiteSpace(normalizedLang) || normalizedLang == "es")
            {
                voices.AddRange(AzureSpanishVoices);
            }
        }

        // Dynamically expose registered voices for all active languages (#119 [TTS])
        foreach (var langProfile in activeLanguages)
        {
            if (!string.IsNullOrWhiteSpace(normalizedLang) &&
                !string.Equals(langProfile.Code, normalizedLang, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(langProfile.DefaultVariant, language?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(langProfile.TtsVoice) &&
                !voices.Any(v => string.Equals(v.Id, langProfile.TtsVoice, StringComparison.OrdinalIgnoreCase)))
            {
                voices.Add(new SpeechVoiceOptionDto(
                    langProfile.TtsVoice,
                    $"{langProfile.NativeName} · {langProfile.TtsVoice}",
                    langProfile.DefaultVariant));
            }
        }

        var preferredVoice = opts.DefaultSpanishVoice;
        if (!string.IsNullOrWhiteSpace(normalizedLang))
        {
            var matchedLang = activeLanguages.FirstOrDefault(l =>
                string.Equals(l.Code, normalizedLang, StringComparison.OrdinalIgnoreCase));
            if (matchedLang is not null && !string.IsNullOrWhiteSpace(matchedLang.TtsVoice) && opts.Provider == SpeechProviderKind.AzureSpeech)
            {
                preferredVoice = matchedLang.TtsVoice;
            }
        }

        var defaultVoice = ResolveVoice(opts, preferredVoice, voices);
        return new SpeechVoicesResponseDto(enabled, opts.Provider.ToString(), defaultVoice, voices);
    }

    public async Task<SpeechPlaybackUrl?> SynthesizeAsync(
        SynthesizeSpeechRequest request,
        CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        if (!IsConfigured(opts))
        {
            return null;
        }

        var cleanedText = CleanTextForSpeech(request.Text);
        if (string.IsNullOrWhiteSpace(cleanedText))
        {
            return null;
        }

        if (cleanedText.Length > SpeechOptions.MaxInputLength)
        {
            cleanedText = cleanedText[..SpeechOptions.MaxInputLength];
        }

        var langCode = LanguageNormalization.Normalize(request.Language);
        var langProfile = await languageRegistry.FindActiveByCodeAsync(langCode, cancellationToken);
        var localeTag = langProfile?.DefaultVariant
            ?? (string.IsNullOrWhiteSpace(request.Language) ? "es-ES" : request.Language.Trim());

        var voicesResponse = await GetVoicesAsync(langCode, cancellationToken);
        var voice = ResolveVoice(opts, request.Voice, voicesResponse.Voices);
        var provider = opts.Provider.ToString();
        var legacyHash = ComputeContentHash(localeTag, voice, cleanedText);
        var contentHash = ProviderHash(provider, legacyHash);


        var result = await cache.EnsureAvailableAsync(
            contentHash,
            async ct =>
            {
                await using var lease = await persistentStore.LockAsync(contentHash, ct);
                var stored = await persistentStore.FindByHashAsync(contentHash, legacyHash, provider, ct);
                var size = await blobs.FindSizeAsync(contentHash, ct);
                if (size is null)
                {
                    var audio = stored?.AudioData;
                    if (audio is not { Length: > 0 })
                    {
                        audio = await audioProvider.GenerateAsync(opts, localeTag, voice, cleanedText, ct);
                    }
                    if (audio.Length == 0) return false;
                    await blobs.UploadAsync(contentHash, audio, ct);
                    size = audio.Length;
                }
                if (stored is null || stored.AudioData.Length > 0 || stored.ContentHash != contentHash)
                    await persistentStore.SaveAsync(new(contentHash, localeTag, voice, cleanedText,
                        AudioMpegContentType, size.Value, provider, stored?.ContentHash), ct);
                return true;
            },
            cancellationToken);

        if (!result)
        {
            return null;
        }
        return await blobs.GetPlaybackUrlAsync(contentHash, cancellationToken);
    }

    /// <summary>
    /// Pre-generates and stores TTS audio for course/lesson words, examples, and dictations.
    /// Skips any text whose content hash already exists in persistent storage (re-synthesizes ONLY changed texts).
    /// </summary>
    public async Task<SpeechPrewarmResultDto> PrewarmTextsAsync(
        IEnumerable<string> rawTexts,
        string language = "es-ES",
        string? requestedVoice = null,
        CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        var langCode = LanguageNormalization.Normalize(language);
        var langProfile = await languageRegistry.FindActiveByCodeAsync(langCode, cancellationToken);
        var localeTag = langProfile?.DefaultVariant ?? language;
        var voicesResponse = await GetVoicesAsync(langCode, cancellationToken);
        var voice = ResolveVoice(opts, requestedVoice, voicesResponse.Voices);

        var cleanedList = rawTexts
            .Select(CleanTextForSpeech)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Length > SpeechOptions.MaxInputLength ? t[..SpeechOptions.MaxInputLength] : t)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (cleanedList.Length == 0 || !IsConfigured(opts))
        {
            return new SpeechPrewarmResultDto(cleanedList.Length, 0, 0, 0);
        }

        var provider = opts.Provider.ToString();
        var hashPairs = cleanedList
            .Select(text => (Text: text, Legacy: ComputeContentHash(localeTag, voice, text)))
            .Select(p => (p.Text, p.Legacy, Hash: ProviderHash(provider, p.Legacy)))
            .ToArray();

        var existingHashes = await persistentStore.GetExistingHashesAsync(
            hashPairs.SelectMany(p => new[] { p.Hash, p.Legacy }), provider,
            cancellationToken);

        var alreadyCached = 0;
        var synthesized = 0;
        var failed = 0;

        foreach (var (text, legacy, hash) in hashPairs)
        {
            if (existingHashes.Contains(hash) || existingHashes.Contains(legacy))
            {
                alreadyCached++;
                continue;
            }

            var playback = await SynthesizeAsync(new SynthesizeSpeechRequest(text, localeTag, voice), cancellationToken);
            if (playback is not null)
            {
                synthesized++;
            }
            else
            {
                failed++;
            }
        }

        return new SpeechPrewarmResultDto(cleanedList.Length, alreadyCached, synthesized, failed);
    }

    public async Task<SpeechPrewarmResultDto> PrewarmCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var source = await catalog.GetCoursePrewarmSourceAsync(courseId, cancellationToken);
        if (source is null)
        {
            return new SpeechPrewarmResultDto(0, 0, 0, 0);
        }

        return await PrewarmTextsAsync(source.Texts, source.TargetLanguage, null, cancellationToken);
    }

    public async Task<(SpeechPlaybackUrl? Audio, bool NotFound)> SynthesizeLexemeAsync(
        Guid lexemeId,
        string? requestedVoice = null,
        CancellationToken cancellationToken = default)
    {
        var source = await catalog.GetLexemeAudioSourceAsync(lexemeId, cancellationToken);
        if (source is null)
        {
            return (null, NotFound: true);
        }

        var playback = await SynthesizeAsync(
            new SynthesizeSpeechRequest(source.Text, source.TargetLanguage, requestedVoice),
            cancellationToken);
        return (playback, NotFound: false);
    }

    private static bool IsConfigured(SpeechOptions opts) =>
        opts.Provider switch
        {
            SpeechProviderKind.OpenAiCompatible => !string.IsNullOrWhiteSpace(opts.Endpoint),
            SpeechProviderKind.AzureSpeech =>
                !string.IsNullOrWhiteSpace(opts.AzureRegion) && !string.IsNullOrWhiteSpace(opts.AzureKey),
            _ => false
        };

    private static string ResolveVoice(
        SpeechOptions opts,
        string? requestedVoice,
        IReadOnlyList<SpeechVoiceOptionDto> allowedVoices)
    {
        if (!string.IsNullOrWhiteSpace(requestedVoice) &&
            allowedVoices.Any(v => string.Equals(v.Id, requestedVoice.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return allowedVoices.First(v => string.Equals(v.Id, requestedVoice.Trim(), StringComparison.OrdinalIgnoreCase)).Id;
        }

        if (!string.IsNullOrWhiteSpace(opts.DefaultSpanishVoice) &&
            allowedVoices.Any(v => string.Equals(v.Id, opts.DefaultSpanishVoice.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return opts.DefaultSpanishVoice.Trim();
        }

        return allowedVoices.Count > 0 ? allowedVoices[0].Id : opts.DefaultSpanishVoice;
    }

    private static string CleanTextForSpeech(string raw) =>
        raw
            .Replace("___", " ", StringComparison.Ordinal)
            .Replace("…", " ", StringComparison.Ordinal)
            .Trim();

    private static string ProviderHash(string provider, string legacyHash) =>
        HashingHelpers.Sha256Hex($"{provider}|{legacyHash}");

    public static string ComputeContentHash(string language, string voice, string cleanedText) =>
        HashingHelpers.Sha256Hex($"{language.Trim().ToLowerInvariant()}|{voice.Trim().ToLowerInvariant()}|{cleanedText}");

    public static string ComputeContentHash(string voice, string cleanedText) =>
        ComputeContentHash("es-es", voice, cleanedText);

}
