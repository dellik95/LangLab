using Azure.Storage.Blobs.Models;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application.Speech;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Speech;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class GenerationRecoveryTests
{
    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    }

    [Fact]
    public async Task Expired_attempt_cannot_publish_or_abandon_the_replacement_on_either_schema()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var clock = new Clock();
        var aiOptions = new DbContextOptionsBuilder<AiDbContext>().UseSqlServer(sql.GetConnectionString(),
            options => options.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options;
        var contentOptions = new DbContextOptionsBuilder<ContentDbContext>().UseSqlServer(sql.GetConnectionString(),
            options => options.MigrationsHistoryTable(ContentSchema.MigrationsHistoryTable, ContentSchema.Name)).Options;
        await using var ai = new AiDbContext(aiOptions);
        await using var content = new ContentDbContext(contentOptions);
        await ai.GetService<IMigrator>().MigrateAsync("20261214135219_ReserveSpendAndBindRequestIdentity");
        await content.GetService<IMigrator>().MigrateAsync("20261214134742_VersionLessonActionsAndLanguageStats");
        const long existingLimit = 41;
        await ai.Database.ExecuteSqlRawAsync("UPDATE ai.TranslationProviderSettings SET MonthlyCharacterLimit = {0} WHERE Name = 'Azure'", existingLimit);
        await ai.Database.MigrateAsync();
        await content.Database.MigrateAsync();
        var provider = await ai.Set<TranslationProviderSettings>().SingleAsync(p => p.Name == "Azure");
        Assert.Equal(existingLimit, provider.MonthlyCharacterLimit);
        Assert.Equal(Guid.Empty, provider.AdmissionRevision);

        await using var nextAi = new AiDbContext(aiOptions);
        await using var nextContent = new ContentDbContext(contentOptions);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var config = new ConfigurationBuilder().Build();
        var translator = new TranslationStore(ai, memory, config, clock);
        var nextTranslator = new TranslationStore(nextAi, memory, config, clock);
        var speech = new EfSpeechAudioCacheStore(content, clock);
        var nextSpeech = new EfSpeechAudioCacheStore(nextContent, clock);
        var owner = Guid.NewGuid();
        var digest = SpeechSynthesisService.ComputeContentHash("voice", "hola");
        var oldTranslation = (await translator.TryStartAsync(owner, digest, default))!.Value;
        var oldSpeech = (await speech.TryStartAsync(digest, default))!.Value;
        Assert.Null(await nextTranslator.TryStartAsync(owner, digest, default));
        Assert.Null(await nextSpeech.TryStartAsync(digest, default));
        clock.UtcNow = clock.UtcNow.AddHours(1);
        var translationTicket = (await nextTranslator.TryStartAsync(owner, digest, default))!.Value;
        var speechTicket = (await nextSpeech.TryStartAsync(digest, default))!.Value;

        var entry = TranslationEntry.Create(owner, "request", "es", "en", "en", "A1", "hola", "hello", "{}", "trace", clock.UtcNow);
        entry.SetOrigin(digest, "", "Manual", "", "");
        var command = new SaveSpeechAudioCommand(digest, "es", "voice", "hola", "audio/mpeg", 3, "test", null);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            speech.TryPublishAsync(oldSpeech, command with { ContentHash = "mismatched" }, default));
        Assert.False(await translator.TryPublishAsync(oldTranslation, entry, default));
        Assert.False(await speech.TryPublishAsync(oldSpeech, command, default));
        Assert.Empty(await ai.TranslationEntries.ToListAsync());
        Assert.Empty(await content.SpeechAudioAssets.ToListAsync());
        await translator.AbandonAsync(oldTranslation);
        await speech.AbandonAsync(oldSpeech);
        Assert.True(await nextTranslator.TryPublishAsync(translationTicket, entry, default));
        Assert.True(await nextSpeech.TryPublishAsync(speechTicket, command, default));
        Assert.Single(await ai.TranslationEntries.ToListAsync());
        Assert.Single(await content.SpeechAudioAssets.ToListAsync());
        Assert.Empty(await ai.Set<PendingGeneration>().ToListAsync());
        Assert.Empty(await content.Set<PendingGeneration>().ToListAsync());

        var abandoned = (await translator.TryStartAsync(Guid.NewGuid(), digest, default))!.Value;
        Assert.Equal(0, await GenerationWork.PurgeExpiredAsync(ai, clock.UtcNow, 1, default));
        clock.UtcNow = clock.UtcNow.AddHours(1);
        Assert.Equal(1, await GenerationWork.PurgeExpiredAsync(ai, clock.UtcNow, 1, default));
        Assert.False(await ai.Set<PendingGeneration>().AnyAsync(x => x.AttemptId == abandoned.AttemptId));
    }

    [Fact]
    public async Task Delegation_refresh_survives_caller_cancellation_and_retries_after_failure()
    {
        var cache = new SpeechDelegationKeyCache();
        var now = DateTimeOffset.UtcNow;
        var first = new TaskCompletionSource<UserDelegationKey>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        Task<UserDelegationKey> Fetch(CancellationToken ct)
        {
            Interlocked.Increment(ref calls);
            return first.Task.WaitAsync(ct);
        }

        using var cancellation = new CancellationTokenSource();
        var leader = cache.GetAsync(now, Fetch, cancellation.Token);
        var waiter = cache.GetAsync(now, Fetch, default);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => leader);
        var key = BlobsModelFactory.UserDelegationKey("user", "tenant", now, now.AddHours(1));
        first.SetResult(key);
        Assert.Same(key, await waiter);
        Assert.Same(key, await cache.GetAsync(now, Fetch, default));
        Assert.Equal(1, calls);
        var later = now.AddHours(2);
        await Assert.ThrowsAsync<IOException>(() => cache.GetAsync(later, _ => throw new IOException(), default));
        var newKey = BlobsModelFactory.UserDelegationKey("user", "tenant", now, later.AddHours(1));
        Assert.Same(newKey, await cache.GetAsync(later, _ => Task.FromResult(newKey), default));
    }
}
