using System.Security.Cryptography;
using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Recovery;

public enum RecoveryArea { Learning, Quota, Billing, Deletion }
public enum RecoveryStatus { Preview, Applied, NoChange, NeedsReview, Stale, PendingDelivery }
public sealed record RecoveryTarget(RecoveryArea Area, Guid Id, string? Language = null);
public sealed record RecoveryResult(RecoveryStatus Status, object Evidence, string? Confirmation = null);

/// <summary>One reviewed target per run. A retry always re-reads both the evidence and the projection.</summary>
public sealed partial class RecoveryRunner(string connectionString, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider time = timeProvider ?? TimeProvider.System;

    private DbContextOptions<T> Options<T>(string schema, string history) where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable(history, schema)).Options;

    public async Task<RecoveryResult> RunAsync(RecoveryTarget target, string? confirmation = null, CancellationToken ct = default)
    {
        var requiresLanguage = target.Area == RecoveryArea.Learning;
        if (target.Id == Guid.Empty || requiresLanguage != !string.IsNullOrWhiteSpace(target.Language))
            throw new ArgumentException("Expected a target ID and a language only for learning recovery.");

        try
        {
            return target.Area switch
            {
                RecoveryArea.Learning => await LearningAsync(target, confirmation, ct),
                RecoveryArea.Quota => await QuotaAsync(target, confirmation, ct),
                RecoveryArea.Billing => await BillingAsync(target, confirmation, ct),
                RecoveryArea.Deletion => await DeletionAsync(target, confirmation, ct),
                _ => throw new ArgumentOutOfRangeException(nameof(target))
            };
        }
        catch (DbUpdateConcurrencyException) { return Stale(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            return Stale();
        }
    }

    private RecoveryResult? Preview(RecoveryTarget target, object evidence, string? confirmation)
    {
        var db = new SqlConnectionStringBuilder(connectionString);
        var snapshot = JsonSerializer.SerializeToUtf8Bytes(new { db.DataSource, db.InitialCatalog, target, evidence });
        var fingerprint = Convert.ToHexStringLower(SHA256.HashData(snapshot));
        if (confirmation is null) return new(RecoveryStatus.Preview, evidence, fingerprint);
        return confirmation == fingerprint ? null : Stale();
    }

    private static RecoveryResult Review(string reason) => new(RecoveryStatus.NeedsReview, reason);
    private static RecoveryResult Stale() => new(RecoveryStatus.Stale, "Data changed. Refresh the preview.");
}
