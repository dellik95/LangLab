using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace LangLab.Api.Speech;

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
    string? Voice = null);

public sealed record SpeechPrewarmResultDto(
    int TotalTexts,
    int AlreadyCached,
    int Synthesized,
    int Failed);

/// <summary>
/// Quota-free TTS synthesis service backed by a 2-tier content-addressed audio cache:
/// L1 HybridCache (RAM) -> L2 SQL DB SpeechAudioAssets (keyed by SHA-256 of voice+text) -> L3 TTS Provider.
/// Re-synthesizes ONLY when a word/phrase text changes (new hash).
/// </summary>
public sealed class SpeechSynthesisService(
    IHttpClientFactory httpClientFactory,
    IOptions<SpeechOptions> options,
    HybridCache cache,
    ISpeechAudioCacheStore persistentStore,
    ILanguageRegistryReader languageRegistry,
    ILogger<SpeechSynthesisService> logger)
{
    public const string HttpClientName = "LangLabSpeechTts";
    private const string AudioMpegContentType = "audio/mpeg";
    private const string Mp3Format = "mp3";
    private const string AzureOutputFormat = "audio-24khz-96kbitrate-mono-mp3";
    private const string SpeechCacheTag = "speech-tts";

    private static readonly HybridCacheEntryOptions AudioCacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(24),
        LocalCacheExpiration = TimeSpan.FromHours(4)
    };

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

    public async Task<byte[]?> SynthesizeAsync(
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
        var cacheKey = $"langlab:speech:mp3:{contentHash}";

        var result = await cache.GetOrCreateAsync(
            cacheKey,
            async ct =>
            {
                // L2 persistent DB lookup (survives restarts, zero TTS call if text unchanged)
                var persisted = await persistentStore.FindByHashAsync(contentHash, legacyHash, provider, ct);
                if (persisted is not null && persisted.AudioData.Length > 0)
                {
                    return persisted.AudioData;
                }

                await using var lease = await persistentStore.LockAsync(contentHash, ct);
                persisted = await persistentStore.FindByHashAsync(contentHash, legacyHash, provider, ct);
                if (persisted is not null) return persisted.AudioData;

                // L3 synthesize via TTS provider only when text is new or changed
                var synthesized = opts.Provider switch
                {
                    SpeechProviderKind.OpenAiCompatible => await SynthesizeOpenAiCompatibleAsync(opts, voice, cleanedText, ct),
                    SpeechProviderKind.AzureSpeech => await SynthesizeAzureAsync(opts, localeTag, voice, cleanedText, ct),
                    _ => []
                };

                if (synthesized.Length > 0)
                {
                    await persistentStore.SaveAsync(
                        new SaveSpeechAudioCommand(
                            ContentHash: contentHash,
                            Language: localeTag,
                            Voice: voice,
                            NormalizedText: cleanedText,
                            ContentType: AudioMpegContentType,
                            AudioData: synthesized,
                            Provider: opts.Provider.ToString()),
                        ct);
                }

                return synthesized;
            },
            AudioCacheOptions,
            tags: [SpeechCacheTag],
            cancellationToken: cancellationToken);

        // Never leave empty audio cached in L1 after a transient TTS provider failure.
        if (result.Length == 0)
        {
            await cache.RemoveAsync(cacheKey, cancellationToken);
        }

        return result;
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

            var bytes = await SynthesizeAsync(new SynthesizeSpeechRequest(text, localeTag, voice), cancellationToken);
            if (bytes is { Length: > 0 })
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
        var source = await persistentStore.GetCoursePrewarmSourceAsync(courseId, cancellationToken);
        if (source is null)
        {
            return new SpeechPrewarmResultDto(0, 0, 0, 0);
        }

        return await PrewarmTextsAsync(source.Texts, source.TargetLanguage, null, cancellationToken);
    }

    public async Task<(byte[]? Audio, bool NotFound)> SynthesizeLexemeAsync(
        Guid lexemeId,
        string? requestedVoice = null,
        CancellationToken cancellationToken = default)
    {
        var source = await persistentStore.GetLexemeAudioSourceAsync(lexemeId, cancellationToken);
        if (source is null)
        {
            return (null, NotFound: true);
        }

        var bytes = await SynthesizeAsync(
            new SynthesizeSpeechRequest(source.Text, source.TargetLanguage, requestedVoice),
            cancellationToken);
        return (bytes, NotFound: false);
    }

    private async Task<byte[]> SynthesizeOpenAiCompatibleAsync(
        SpeechOptions opts,
        string voice,
        string text,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        using var message = new HttpRequestMessage(HttpMethod.Post, opts.Endpoint);
        if (!string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey);
        }

        var payload = JsonSerializer.Serialize(new
        {
            model = voice,
            voice,
            input = text,
            response_format = Mp3Format
        });

        message.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        try
        {
            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "OpenAI-compatible TTS returned HTTP {StatusCode} for voice {Voice}.",
                    (int)response.StatusCode,
                    voice);
                return [];
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "OpenAI-compatible TTS synthesis failed for voice {Voice}.", voice);
            return [];
        }
    }

    private async Task<byte[]> SynthesizeAzureAsync(
        SpeechOptions opts,
        string xmlLang,
        string voice,
        string text,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var endpoint = $"https://{opts.AzureRegion}.tts.speech.microsoft.com/cognitiveservices/v1";
        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint);
        message.Headers.Add("Ocp-Apim-Subscription-Key", opts.AzureKey);
        message.Headers.Add("X-Microsoft-OutputFormat", AzureOutputFormat);
        message.Headers.UserAgent.ParseAdd("LangLab-TTS/1.0");

        var escapedText = SecurityElement.Escape(text) ?? text;
        var rawLang = string.IsNullOrWhiteSpace(xmlLang) ? "es-ES" : xmlLang.Trim();
        var safeLang = SecurityElement.Escape(rawLang) ?? "es-ES";
        var safeVoice = SecurityElement.Escape(voice) ?? voice;
        var ssml = $"""<speak version='1.0' xml:lang='{safeLang}'><voice xml:lang='{safeLang}' name='{safeVoice}'>{escapedText}</voice></speak>""";
        message.Content = new StringContent(ssml, Encoding.UTF8, "application/ssml+xml");

        try
        {
            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Azure Speech TTS returned HTTP {StatusCode} for voice {Voice}.",
                    (int)response.StatusCode,
                    voice);
                return [];
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Azure Speech TTS synthesis failed for voice {Voice}.", voice);
            return [];
        }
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

    public static string ContentType => AudioMpegContentType;
}

public static class SpeechServiceCollectionExtensions
{
    public static IServiceCollection AddLangLabSpeech(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<SpeechOptions>(configuration.GetSection(SpeechOptions.SectionName));
        services.AddHttpClient(SpeechSynthesisService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
        });
        services.AddScoped<SpeechSynthesisService>();
        return services;
    }
}
