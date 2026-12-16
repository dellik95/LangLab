using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Privacy;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.MsSql;
using Xunit;

namespace LangLab.Api.Tests;

[Trait(TestCategories.Category, TestCategories.Integration)]
public sealed class DeletionRecoveryTests
{
    // Interrupt the caller after Ai has committed deletion, before Identity sees its result.
    private sealed class InterruptAfterCommit(IDataRetentionHandler inner) : IDataRetentionHandler
    {
        public string ModuleName => inner.ModuleName;
        public Task<DataPurgeResult> PurgeExpiredDataAsync(DataRetentionPolicyOptions p, DateTimeOffset now, CancellationToken ct) =>
            inner.PurgeExpiredDataAsync(p, now, ct);
        public Task<UserDataExportSection> ExportUserDataAsync(Guid user, CancellationToken ct) => inner.ExportUserDataAsync(user, ct);
        public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(Guid request, Guid user, DateTimeOffset now, CancellationToken ct)
        {
            await inner.DeleteOrAnonymizeUserDataAsync(request, user, now, ct);
            throw new IOException("Simulated interruption after commit");
        }
    }

    [Fact]
    public async Task ConcurrentRecoveryResumesConfirmedRequestAndKeepsOriginalModuleCounts()
    {
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync();
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
            b.UseSetting("ConnectionStrings:DefaultConnection", sql.GetConnectionString()));
        Guid owner;
        Guid request;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var identity = sp.GetRequiredService<IdentityDbContext>();
            var ai = sp.GetRequiredService<AiDbContext>();
            await identity.Database.MigrateAsync();
            await ai.Database.MigrateAsync();
            await sp.GetRequiredService<ContentDbContext>().Database.MigrateAsync();
            await sp.GetRequiredService<BillingDbContext>().Database.MigrateAsync();
            var hasher = sp.GetRequiredService<IPasswordHasherService>();
            const string password = "Local-test-secret1!";
            var user = User.Register((Email)Email.Create("recovery@example.invalid").Value!, hasher.HashPassword(password), "Test", "uk", "es");
            user.ConfirmEmail(DateTimeOffset.UtcNow);
            owner = user.Id;
            identity.Users.Add(user);
            await identity.SaveChangesAsync();
            ai.TranslationEntries.Add(TranslationEntry.Create(owner, "first", "uk", "es", "uk", "A1", "Так", "Sí", "{}", "trace", DateTimeOffset.UtcNow));
            await ai.SaveChangesAsync();

            var modules = sp.GetServices<IDataRetentionHandler>().Select(h =>
                h is LangLab.Ai.Infrastructure.Retention.AiDataRetentionHandler ? new InterruptAfterCommit(h) : h);
            var service = new PrivacyDataRequestService(sp.GetRequiredService<IPrivacyRequestRepository>(), modules,
                hasher, sp.GetRequiredService<IOptions<DataRetentionPolicyOptions>>(), sp.GetRequiredService<IClock>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<PrivacyDataRequestService>.Instance);
            var response = await service.CreateAsync(owner, new(DataRequestType.Delete, password), "test");
            Assert.Equal(PrivacyResultKind.Accepted, response.Kind);
            var pending = await identity.DataRequests.SingleAsync();
            request = pending.Id;
            Assert.Equal(DataRequestStatus.Pending, pending.Status);
            Assert.Equal(UserStatus.Blocked, user.Status);
            Assert.Equal(1, (await ai.Set<DeletionReceipt>().SingleAsync()).RecordsDeleted);
        }

        async Task Resume()
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<PrivacyDataRequestService>().ResumeDeletionAsync(owner, default);
        }
        await Task.WhenAll(Resume(), Resume());
        using var check = app.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.Equal(DataRequestStatus.Completed, (await db.DataRequests.SingleAsync()).Status);
        Assert.Equal(UserStatus.Deleted, (await db.Users.SingleAsync()).Status);
        var audit = await db.AuditEntries.SingleAsync(x => x.Action == AuditAction.AccountDeleted);
        using var detail = System.Text.Json.JsonDocument.Parse(audit.NewValueJson!);
        var results = detail.RootElement.GetProperty("modules").EnumerateArray().ToArray();
        Assert.Equal(4, results.Length);
        Assert.Equal(1, results.Single(x => x.GetProperty("ModuleName").GetString() == "Ai").GetProperty("RecordsDeleted").GetInt32());
        Assert.Equal(request, (await db.Set<DeletionReceipt>().SingleAsync()).Id);

        // A stale worker finishing after the original commit must return the original counts.
        var billing = check.ServiceProvider.GetRequiredService<BillingDbContext>();
        var winner = await billing.Set<DeletionReceipt>().AsNoTracking().SingleAsync();
        var stale = winner with { RecordsAnonymized = winner.RecordsAnonymized + 1 };
        billing.Add(stale);
        Assert.Equal(winner, await billing.SaveDeletionAsync(stale, default));
    }
}
