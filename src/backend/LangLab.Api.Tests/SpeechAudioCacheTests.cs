using System.Net;
using LangLab.Api.Speech;
using LangLab.Content.Contracts;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Speech;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class SpeechAudioCacheTests
{
    private sealed class CountingTtsHttpHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            var fakeMp3 = new byte[] { 0x49, 0x44, 0x33, (byte)CallCount, 0x01, 0x02 };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(fakeMp3)
            });
        }
    }

    private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubLanguageRegistryReader : ILanguageRegistryReader
    {
        private static readonly LanguageProfileDto Spanish = new(
            Code: "es",
            DefaultVariant: "es-ES",
            NativeName: "Español",
            DisplayNames: new Dictionary<string, string> { ["uk"] = "Іспанська", ["en"] = "Spanish" },
            IsEnabled: true,
            LevelScale: "CEFR",
            WritingDirection: "ltr",
            AccentColor: "#C84B24",
            SpecialChars: ["á", "é", "í", "ó", "ú", "ü", "ñ", "¿", "¡"],
            TtsVoice: SpeechOptions.DefaultPiperSpanishVoice,
            SttLocale: "es-ES",
            NormalizationProfile: "es");

        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<LanguageProfileDto>>([Spanish]);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default)
            => Task.FromResult<LanguageProfileDto?>(
                string.Equals(code, "es", StringComparison.OrdinalIgnoreCase) ? Spanish : null);
    }

    private static HybridCache CreateFreshHybridCache()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    [Fact]
    public async Task SynthesizeAsync_PersistsAudioInDb_SkipsTtsWhenTextUnchanged_AndResynthesizesOnlyWhenTextChanges()
    {
        var dbOptions = new DbContextOptionsBuilder<ContentDbContext>()
            .UseInMemoryDatabase($"speech_cache_{Guid.NewGuid():N}")
            .Options;

        await using var db = new ContentDbContext(dbOptions);
        var store = new EfSpeechAudioCacheStore(db);
        var httpHandler = new CountingTtsHttpHandler();
        var httpClient = new HttpClient(httpHandler);
        var clientFactory = new SingleClientFactory(httpClient);
        var speechOptions = Options.Create(new SpeechOptions
        {
            Provider = SpeechProviderKind.OpenAiCompatible,
            Endpoint = "https://tts.local/v1/audio/speech",
            DefaultSpanishVoice = SpeechOptions.DefaultPiperSpanishVoice
        });

        var languageRegistry = new StubLanguageRegistryReader();

        // 1. First request synthesizes via TTS provider and persists to DB
        var svc1 = new SpeechSynthesisService(
            clientFactory,
            speechOptions,
            CreateFreshHybridCache(),
            store,
            languageRegistry,
            NullLogger<SpeechSynthesisService>.Instance);

        var bytes1 = await svc1.SynthesizeAsync(new SynthesizeSpeechRequest("Buenos días", "es-ES"));
        Assert.NotNull(bytes1);
        Assert.Equal(1, httpHandler.CallCount);
        Assert.Equal(1, await db.SpeechAudioAssets.CountAsync());

        // 2. Second request after a simulated restart (brand-new HybridCache!) hits DB with 0 TTS calls
        var svcAfterRestart = new SpeechSynthesisService(
            clientFactory,
            speechOptions,
            CreateFreshHybridCache(),
            store,
            languageRegistry,
            NullLogger<SpeechSynthesisService>.Instance);

        var bytes2 = await svcAfterRestart.SynthesizeAsync(new SynthesizeSpeechRequest("Buenos días", "es-ES"));
        Assert.Equal(bytes1, bytes2);
        Assert.Equal(1, httpHandler.CallCount); // ZERO extra TTS calls!

        // 3. Prewarm with 1 unchanged word + 1 changed/new word synthesizes ONLY the changed word
        var prewarm = await svcAfterRestart.PrewarmTextsAsync(["Buenos días", "Buenas noches"]);
        Assert.Equal(2, prewarm.TotalTexts);
        Assert.Equal(1, prewarm.AlreadyCached);
        Assert.Equal(1, prewarm.Synthesized);
        Assert.Equal(0, prewarm.Failed);
        Assert.Equal(2, httpHandler.CallCount);
        Assert.Equal(2, await db.SpeechAudioAssets.CountAsync());
    }
}
