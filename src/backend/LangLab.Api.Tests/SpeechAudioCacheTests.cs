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
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class SpeechAudioCacheTests
{
    private sealed class CountingTtsHttpHandler : HttpMessageHandler
    {
        private int calls;
        public int CallCount => Volatile.Read(ref calls);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref calls);
            await Task.Delay(30, cancellationToken);
            var fakeMp3 = new byte[] { 0x49, 0x44, 0x33, (byte)call, 0x01, 0x02 };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(fakeMp3)
            };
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
    public async Task IndependentCaches_ShareOneSqlGeneration_AndReuseExistingProviderAudio()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var dbOptions = new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(sql.GetConnectionString()).Options;
        await using var seed = new ContentDbContext(dbOptions);
        await seed.Database.MigrateAsync();
        var provider = SpeechProviderKind.OpenAiCompatible;
        var voice = SpeechOptions.DefaultPiperSpanishVoice;
        var legacyHash = SpeechSynthesisService.ComputeContentHash("es-ES", voice, "Hola");
        byte[] legacyAudio = [1, 2, 3];
        await new EfSpeechAudioCacheStore(seed).SaveAsync(new(legacyHash, "es-ES", voice, "Hola", "audio/mpeg", legacyAudio, provider.ToString()));

        var handler = new CountingTtsHttpHandler();
        using var http = new HttpClient(handler);
        async Task<byte[]?> ReadAsync(string text, SpeechProviderKind kind)
        {
            await using var db = new ContentDbContext(dbOptions);
            var options = Options.Create(new SpeechOptions { Provider = kind, Endpoint = "https://tts.local",
                AzureRegion = "test", AzureKey = "test", DefaultSpanishVoice = voice });
            var service = new SpeechSynthesisService(new SingleClientFactory(http), options, CreateFreshHybridCache(),
                new EfSpeechAudioCacheStore(db), new StubLanguageRegistryReader(), NullLogger<SpeechSynthesisService>.Instance);
            return await service.SynthesizeAsync(new(text, "es", voice));
        }

        Assert.Equal(legacyAudio, await ReadAsync("Hola", provider));
        Assert.Equal(0, handler.CallCount);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ReadAsync("Nueva frase", provider)));
        Assert.All(results, result => Assert.Equal(results[0], result));
        Assert.Equal(1, handler.CallCount);
        var differentProvider = await ReadAsync("Hola", SpeechProviderKind.AzureSpeech);
        Assert.NotEqual(legacyAudio, differentProvider);
        Assert.Equal(differentProvider, await ReadAsync("Hola", SpeechProviderKind.AzureSpeech));
        Assert.Equal(2, handler.CallCount);
        Assert.Equal(3, await seed.SpeechAudioAssets.CountAsync());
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

        EventHandler<SavingChangesEventArgs> rejectWrite = (_, _) => throw new DbUpdateException("Storage unavailable");
        db.SavingChanges += rejectWrite;
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => svc1.SynthesizeAsync(new("Hasta luego", "es")));
            Assert.Single(await db.SpeechAudioAssets.AsNoTracking().ToListAsync());
        }
        finally
        {
            db.SavingChanges -= rejectWrite;
        }
        var retry = await svc1.SynthesizeAsync(new("Hasta luego", "es"));
        Assert.NotEmpty(retry!);
        Assert.Equal(3, httpHandler.CallCount);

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
        Assert.Equal(3, httpHandler.CallCount); // Restored from SQL without another provider call.

        // 3. Prewarm with 1 unchanged word + 1 changed/new word synthesizes ONLY the changed word
        var prewarm = await svcAfterRestart.PrewarmTextsAsync(["Buenos días", "Buenas noches"]);
        Assert.Equal(2, prewarm.TotalTexts);
        Assert.Equal(1, prewarm.AlreadyCached);
        Assert.Equal(1, prewarm.Synthesized);
        Assert.Equal(0, prewarm.Failed);
        Assert.Equal(4, httpHandler.CallCount);
        Assert.Equal(3, await db.SpeechAudioAssets.CountAsync());
    }
}
