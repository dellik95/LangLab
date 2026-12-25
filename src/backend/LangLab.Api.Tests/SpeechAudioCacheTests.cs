using System.Net;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Configuration;
using LangLab.Content.Contracts;
using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Contracts;
using LangLab.Speech.Domain.Entities;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Speech.Infrastructure.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class SpeechAudioCacheTests
{
    private sealed class MemoryBlobs : ISpeechBlobStore
    {
        private readonly Dictionary<string, byte[]> files = [];
        public Task<int?> FindSizeAsync(string hash, CancellationToken ct) =>
            Task.FromResult(files.TryGetValue(hash, out var bytes) ? (int?)bytes.Length : null);
        public Task UploadAsync(string hash, byte[] audio, CancellationToken ct)
        {
            files.Add(hash, audio);
            return Task.CompletedTask;
        }
        public Task<SpeechPlaybackUrl> GetPlaybackUrlAsync(string hash, CancellationToken ct) =>
            Task.FromResult(new SpeechPlaybackUrl(new Uri($"https://storage.test/{hash}.mp3"), DateTimeOffset.UtcNow.AddMinutes(15)));
    }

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

    private sealed class StubSpeechSourceCatalog : ISpeechSourceCatalogReader
    {
        public Task<CourseAudioPrewarmSourceDto?> GetCoursePrewarmSourceAsync(Guid courseId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CourseAudioPrewarmSourceDto?>(null);
        public Task<LexemeAudioSourceDto?> GetLexemeAudioSourceAsync(Guid lexemeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<LexemeAudioSourceDto?>(null);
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
        await using var sql = TestContainers.CreateSqlServer();
        var key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await using var azurite = TestContainers.CreateAzurite("speechtests", key);
        await Task.WhenAll(sql.StartAsync(), azurite.StartAsync());
        var endpoint = $"http://{azurite.Hostname}:{azurite.GetMappedPublicPort(10000)}/speechtests";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:SpeechBlobs"] = $"DefaultEndpointsProtocol=http;AccountName=speechtests;AccountKey={key};BlobEndpoint={endpoint}"
        }).Build();
        var blobs = new AzureSpeechBlobStore(Options.Create(new SpeechOptions { BlobConnectionString = config.GetConnectionString("SpeechBlobs") }));
        using var player = new HttpClient();
        var dbOptions = new DbContextOptionsBuilder<SpeechDbContext>().UseSqlServer(sql.GetConnectionString()).Options;
        await using var seed = new SpeechDbContext(dbOptions);
        await seed.Database.MigrateAsync();
        var provider = SpeechProviderKind.OpenAiCompatible;
        var voice = SpeechOptions.DefaultPiperSpanishVoice;
        var contentHash = SpeechSynthesisService.ComputeContentHash(provider.ToString(), "es-ES", voice, "Hola");
        byte[] cachedAudio = [1, 2, 3];
        seed.SpeechAudioAssets.Add(SpeechAudioAsset.Create(contentHash, "es-ES", voice, "Hola", "audio/mpeg", cachedAudio, provider.ToString(), DateTimeOffset.UtcNow));
        await seed.SaveChangesAsync();

        var handler = new CountingTtsHttpHandler();
        using var http = new HttpClient(handler);
        async Task<byte[]?> ReadAsync(string text, SpeechProviderKind kind)
        {
            await using var db = new SpeechDbContext(dbOptions);
            var options = Options.Create(new SpeechOptions { Provider = kind, Endpoint = "https://tts.local",
                AzureRegion = "test", AzureKey = "test", DefaultSpanishVoice = voice });
            var service = new SpeechSynthesisService(new SpeechAudioProvider(new SingleClientFactory(http), NullLogger<SpeechAudioProvider>.Instance), options, new SpeechAvailabilityCache(CreateFreshHybridCache()),
                new SpeechAudioCacheStore(db), blobs, new StubLanguageRegistryReader(), new StubSpeechSourceCatalog());
            var playback = await service.SynthesizeAsync(new(text, "es", voice));
            Assert.NotNull(playback);
            Assert.Contains("sp=r", playback.Url.Query);
            using var response = await player.GetAsync(playback.Url);
            response.EnsureSuccessStatusCode();
            Assert.Equal("audio/mpeg", response.Content.Headers.ContentType?.MediaType);
            Assert.InRange(playback.ExpiresAt, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(16));
            return await response.Content.ReadAsByteArrayAsync();
        }

        Assert.Equal(cachedAudio, await ReadAsync("Hola", provider));
        Assert.Equal(0, handler.CallCount);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ReadAsync("Nueva frase", provider)));
        Assert.All(results, result => Assert.Equal(results[0], result));
        Assert.Equal(1, handler.CallCount);
        var differentProvider = await ReadAsync("Hola", SpeechProviderKind.AzureSpeech);
        Assert.NotEqual(cachedAudio, differentProvider);
        Assert.Equal(differentProvider, await ReadAsync("Hola", SpeechProviderKind.AzureSpeech));
        Assert.Equal(2, handler.CallCount);
        Assert.Equal(3, await seed.SpeechAudioAssets.CountAsync());
        Assert.All(await seed.SpeechAudioAssets.AsNoTracking().ToListAsync(), asset => Assert.Empty(asset.AudioData));
    }

    [Fact]
    public async Task UploadSurvivesMetadataFailure_AndPrewarmOnlySynthesizesNewText()
    {
        var dbOptions = new DbContextOptionsBuilder<SpeechDbContext>()
            .UseInMemoryDatabase($"speech_cache_{Guid.NewGuid():N}")
            .Options;

        await using var db = new SpeechDbContext(dbOptions);
        var store = new SpeechAudioCacheStore(db);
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
        var blobs = new MemoryBlobs();

        // 1. First request synthesizes via TTS provider and persists to DB
        var svc1 = new SpeechSynthesisService(
            new SpeechAudioProvider(clientFactory, NullLogger<SpeechAudioProvider>.Instance),
            speechOptions,
            new SpeechAvailabilityCache(CreateFreshHybridCache()),
            store,
            blobs,
            languageRegistry,
            new StubSpeechSourceCatalog());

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
        Assert.NotNull(retry);
        Assert.Equal(2, httpHandler.CallCount);

        // 2. Second request after a simulated restart (brand-new HybridCache!) hits DB with 0 TTS calls
        var svcAfterRestart = new SpeechSynthesisService(
            new SpeechAudioProvider(clientFactory, NullLogger<SpeechAudioProvider>.Instance),
            speechOptions,
            new SpeechAvailabilityCache(CreateFreshHybridCache()),
            store,
            blobs,
            languageRegistry,
            new StubSpeechSourceCatalog());

        var bytes2 = await svcAfterRestart.SynthesizeAsync(new SynthesizeSpeechRequest("Buenos días", "es-ES"));
        Assert.Equal(bytes1!.Url, bytes2!.Url);
        Assert.Equal(2, httpHandler.CallCount); // Restored from SQL without another provider call.

        // 3. Prewarm with 1 unchanged word + 1 changed/new word synthesizes ONLY the changed word
        var prewarm = await svcAfterRestart.PrewarmTextsAsync(["Buenos días", "Buenas noches"]);
        Assert.Equal(2, prewarm.TotalTexts);
        Assert.Equal(1, prewarm.AlreadyCached);
        Assert.Equal(1, prewarm.Synthesized);
        Assert.Equal(0, prewarm.Failed);
        Assert.Equal(3, httpHandler.CallCount);
        Assert.Equal(3, await db.SpeechAudioAssets.CountAsync());
    }
}
