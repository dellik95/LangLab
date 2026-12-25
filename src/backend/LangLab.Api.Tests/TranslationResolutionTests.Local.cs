using System.Diagnostics;
using System.Net.Http.Json;
using LangLab.Ai.Contracts;
using LangLab.Translation.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Translation.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Translation.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed partial class TranslationResolutionTests
{
    private sealed class LocalProviderFactAttribute : FactAttribute
    {
        public LocalProviderFactAttribute(string variable)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable)))
                Skip = $"Set {variable} for this local test.";
        }
    }

    [LocalProviderFact("LANGLAB_LOCAL_OLLAMA_MODEL")]
    [Trait(TestCategories.LiveProvider, TestCategories.Required)]
    public async Task Evaluate_local_translator_with_native_schema()
    {
        var model = Environment.GetEnvironmentVariable("LANGLAB_LOCAL_OLLAMA_MODEL")!;
        await using var app = CreateApp(live: true).WithWebHostBuilder(b => b
            .UseSetting("AI:Provider", "Ollama").UseSetting("AI:EmbeddingProvider", "None")
            .UseSetting("AI:Ollama:Endpoint", "http://127.0.0.1:11434/v1").UseSetting("AI:Ollama:Model", model)
            .UseSetting("AI:Agents:translator:Temperature", "0").UseSetting("AI:AllowRequestModelOverride", "false"));
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TranslationDbContext>();
        foreach (var provider in await db.Set<TranslationProviderSettings>().ToListAsync())
            provider.Enabled = provider.Name == TranslationProviderNames.Ai;
        await db.SaveChangesAsync();
        using var client = await LoginAsync(app, "admin", TimeSpan.FromMinutes(6));

        (string From, string To, string Text, string? Context, string[] Expected)[] cases =
        [
            ("es", "uk", "¿Qué tal? — Muy bien, gracias. ¿Y tú?", null, ["як справи", "як ти", "як життя"]),
            ("es", "uk", "Hasta mañana", null, ["завтра"]),
            ("uk", "es", "Доброго ранку", null, ["buenos días"]),
            ("uk", "es", "Дякую за допомогу", null, ["gracias"]),
            ("es", "uk", "banco", "Me senté en un banco del parque.", ["лавк", "лавц", "лава", "лавоч"]),
            ("es", "uk", "banco", "Deposité dinero en el banco.", ["банк"]),
            ("en", "es", "I am hungry", null, ["hambre", "hambrient"]),
            ("es", "en", "¿Dónde está la estación?", null, ["station"])
        ];
        var accepted = 0;
        var matched = 0;
        foreach (var item in cases)
        {
            var locale = item.From == "en" || item.To == "en" ? "en" : "uk";
            var timer = Stopwatch.StartNew();
            using var response = await client.PostAsJsonAsync(Route,
                new TranslateTextRequest(item.From, item.To, item.Text, "A1", item.Context, locale, Operation: TranslationOperations.Explain));
            if (!response.IsSuccessStatusCode)
            {
                output.WriteLine($"{item.Text} HTTP {(int)response.StatusCode}");
                continue;
            }
            var result = (await response.Content.ReadFromJsonAsync<TranslationResultDto>())!;
            Assert.False(result.FromIdempotentCache);
            Assert.Equal(model, result.Model);
            Assert.Equal("Ollama", result.Provider);
            accepted++;
            var match = item.Expected.Any(s => result.Translation.Contains(s, StringComparison.OrdinalIgnoreCase));
            if (match) matched++;
            output.WriteLine($"{item.Text} => {result.Translation} | match={match} | {timer.ElapsedMilliseconds}ms");
        }
        output.WriteLine($"{model} accepted={accepted}/{cases.Length} matched={matched}/{cases.Length}");
        Assert.Equal(cases.Length, accepted);
        var aiDb = scope.ServiceProvider.GetRequiredService<AiDbContext>();
        Assert.All(await aiDb.AiExecutionLogs.ToListAsync(), x => Assert.Equal(0m, x.CostUsd));
    }

    [LocalProviderFact("LANGLAB_SYNTHETIC_SPEECH_FILE")]
    [Trait(TestCategories.LiveProvider, TestCategories.Required)]
    public async Task Local_speech_recognition_uses_the_recording_and_ignores_the_hint()
    {
        var file = Environment.GetEnvironmentVariable("LANGLAB_SYNTHETIC_SPEECH_FILE")!;
        var endpoint = Environment.GetEnvironmentVariable("LANGLAB_LOCAL_SPEECH_ENDPOINT");
        await using var app = CreateApp().WithWebHostBuilder(b => b.UseSetting("AI:SpeechAnalysis:Endpoint", endpoint));
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ContentDbContext>().Database.MigrateAsync();
        using var client = await LoginAsync(app, "admin");
        var request = new CreateSpeechAttemptRequest("Buenos días, muchas gracias.", ConsentGranted: true,
            AudioBase64: Convert.ToBase64String(await File.ReadAllBytesAsync(file)), AudioContentType: "audio/wav",
            SpokenTranscriptHint: "Una mesa verde.");
        const string route = "/api/ai/speech-attempts";
        using var first = await client.PostAsJsonAsync(route, request);
        first.EnsureSuccessStatusCode();
        var correct = (await first.Content.ReadFromJsonAsync<SpeechAttemptDto>())!;
        using var second = await client.PostAsJsonAsync(route, request with { ExpectedText = "Una mesa verde." });
        second.EnsureSuccessStatusCode();
        var wrong = (await second.Content.ReadFromJsonAsync<SpeechAttemptDto>())!;
        Assert.Contains("gracias", correct.Transcript, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(correct.Transcript, wrong.Transcript);
        Assert.True(correct.AccuracyScore > wrong.AccuracyScore);
        output.WriteLine($"Recognized {correct.Transcript} | accuracy {correct.AccuracyScore} vs {wrong.AccuracyScore}");
    }
}
