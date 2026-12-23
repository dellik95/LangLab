using Azure.Storage.Blobs.Models;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Identity.Contracts.Privacy;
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
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class GenerationRecoveryTests
{
    [Fact]
    public async Task Paid_job_recovers_once_without_provider_and_expiry_releases_only_expired_budget()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var clock = new Clock();
        var options = new DbContextOptionsBuilder<AiDbContext>().UseSqlServer(sql.GetConnectionString(),
            sqlOptions => sqlOptions.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options;
        await using var db = new AiDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var old = clock.UtcNow - AiLimits.ReservationLifetime - TimeSpan.FromMinutes(1);
        const string agent = AiAgentKeys.ExerciseGenerator;
        const string period = "2026-12";
        const string output = """{"exercises":[{"exerciseType":"MultipleChoice","difficulty":"Easy","prompt":"hola","explanation":"hi","options":["hi","bye","no"],"correctIndex":0}]}""";
        var quota = AiQuota.Create(user, agent, period, 1000, 10m, old);
        db.AiQuotas.Add(quota);
        GenerationJob Seed(string key, string? json, DateTimeOffset started)
        {
            var job = GenerationJob.Create(user, key, "es", "uk", "A2", "travel", "MultipleChoice", 1, old);
            db.GenerationJobs.Add(job);
            var reservation = UsageReservation.Create(user, job.AgentRequestId(), agent, period, 20, 1m, "hash", "trace", started);
            if (json is null) quota.Reserve(20, 1m, started, quota.MonthlyTokenLimit);
            else reservation.MarkCommitted(json, started);
            db.UsageReservations.Add(reservation);
            return job;
        }
        var paid = Seed("paid", output, old);
        var ambiguous = Seed("ambiguous", """
            {"exercises":[{"exerciseType":"MultipleChoice","difficulty":"Easy","prompt":"hola",
              "explanation":"hi","options":["bye"," BYE ","hi","no"],"correctIndex":2}]}
            """, old);
        var broken = Seed("broken", "{", old);
        var expired = Seed("expired", null, old);
        var live = Seed("live", null, clock.UtcNow);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IClock>(clock)
            .AddScoped(_ => new AiDbContext(options)).AddScoped<ExerciseJobRecovery>()
            .AddSingleton<ExerciseJobRecoveryWorker>().BuildServiceProvider(validateScopes: true);
        var worker = services.GetRequiredService<ExerciseJobRecoveryWorker>();
        await Task.WhenAll(worker.RunOnceAsync(default), worker.RunOnceAsync(default));
        Assert.Equal(0, await worker.RunOnceAsync(default));
        var jobs = await db.GenerationJobs.Include(x => x.Exercises).ToDictionaryAsync(x => x.Id);
        Assert.Equal(GenerationJobStatus.Completed, jobs[paid.Id].Status);
        Assert.Equal("hola", Assert.Single(jobs[paid.Id].Exercises).Prompt);
        Assert.Equal(GenerationJobStatus.ValidationFailed, jobs[ambiguous.Id].Status);
        Assert.Empty(jobs[ambiguous.Id].Exercises);
        Assert.Equal(GenerationJobStatus.ValidationFailed, jobs[broken.Id].Status);
        Assert.Equal(GenerationJobStatus.Failed, jobs[expired.Id].Status);
        Assert.Equal(GenerationJobStatus.Pending, jobs[live.Id].Status);
        Assert.Equal(1m, (await db.AiQuotas.SingleAsync()).ReservedUsd);
        Assert.Single(await db.GeneratedExercises.ToListAsync());
    }

    [Fact]
    public async Task Paid_job_survives_retention_and_recovers_behind_a_full_page_of_live_reservations()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        var clock = new Clock();
        var options = new DbContextOptionsBuilder<AiDbContext>().UseSqlServer(sql.GetConnectionString(),
            builder => builder.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name)).Options;
        await using var db = new AiDbContext(options);
        await db.Database.MigrateAsync();
        var user = Guid.NewGuid();
        var old = clock.UtcNow - AiLimits.ReservationRetention - TimeSpan.FromDays(1);
        const string agent = AiAgentKeys.ExerciseGenerator;
        const string period = "2026-12";
        const string output = """{"exercises":[{"exerciseType":"TrueFalse","difficulty":"Easy","prompt":"hola","explanation":"hi","statement":"hi","correctBool":true}]}""";
        var quota = AiQuota.Create(user, agent, period, 1000, 100m, old);
        db.AiQuotas.Add(quota);
        for (var i = 0; i < AiLimits.ReservationCleanupBatch; i++)
        {
            var job = GenerationJob.Create(user, $"live-{i}", "es", "uk", "A2", "travel", "TrueFalse", 1, old);
            db.GenerationJobs.Add(job);
            quota.Reserve(1, 1m, clock.UtcNow, quota.MonthlyTokenLimit);
            db.UsageReservations.Add(UsageReservation.Create(user, job.AgentRequestId(), agent, period,
                1, 1m, "hash", "trace", clock.UtcNow));
        }
        var paid = GenerationJob.Create(user, "paid", "es", "uk", "A2", "travel", "TrueFalse", 1, old.AddMinutes(1));
        db.GenerationJobs.Add(paid);
        var receipt = UsageReservation.Create(user, paid.AgentRequestId(), agent, period, 1, 1m, "hash", "trace", old);
        receipt.MarkCommitted(output, old);
        db.UsageReservations.Add(receipt);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var retention = new AiDataRetentionHandler(db);
        var policy = new DataRetentionPolicyOptions();
        await retention.PurgeExpiredDataAsync(policy, clock.UtcNow);
        Assert.True(await db.UsageReservations.AnyAsync(r => r.Id == receipt.Id));
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IClock>(clock)
            .AddScoped(_ => new AiDbContext(options)).AddScoped<ExerciseJobRecovery>()
            .AddSingleton<ExerciseJobRecoveryWorker>().BuildServiceProvider(validateScopes: true);
        Assert.Equal(1, await services.GetRequiredService<ExerciseJobRecoveryWorker>().RunOnceAsync(default));
        Assert.Equal(GenerationJobStatus.Completed, (await db.GenerationJobs.SingleAsync(j => j.Id == paid.Id)).Status);
        Assert.Equal(AiLimits.ReservationCleanupBatch, await db.GenerationJobs.CountAsync(j => j.Status == GenerationJobStatus.Pending));
        await retention.PurgeExpiredDataAsync(policy, clock.UtcNow);
        Assert.False(await db.UsageReservations.AnyAsync(r => r.Id == receipt.Id));
    }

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
        Assert.Equal(Guid.Empty, provider.PolicyRevision);
        var google = await ai.Set<TranslationProviderSettings>().SingleAsync(p => p.Name == "Google");
        Assert.Equal(450_000, google.MonthlyCharacterLimit);
        var admissionState = await ai.TranslationAdmissionStates.SingleAsync(s => s.Name == "Azure");
        Assert.Equal(Guid.Empty, admissionState.Revision);

        await using var nextAi = new AiDbContext(aiOptions);
        await using var nextContent = new ContentDbContext(contentOptions);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var config = Options.Create(new TranslationOptions());
        var translator = new TranslationStore(ai, memory, config, clock);
        var nextTranslator = new TranslationStore(nextAi, memory, config, clock);
        var speech = new EfSpeechAudioCacheStore(content, clock);
        var nextSpeech = new EfSpeechAudioCacheStore(nextContent, clock);
        var owner = Guid.NewGuid();
        var digest = SpeechSynthesisService.ComputeContentHash("OpenAiCompatible", "es-ES", "voice", "hola");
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
