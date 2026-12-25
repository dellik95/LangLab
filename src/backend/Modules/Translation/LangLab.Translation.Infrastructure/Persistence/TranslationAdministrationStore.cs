using Microsoft.Data.SqlClient;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using LangLab.Identity.Contracts;

namespace LangLab.Translation.Infrastructure.Persistence;

public sealed class TranslationAdministrationStore(TranslationDbContext db) : ITranslationAdministrationStore
{
    public Task<List<ProviderUsage>> GetUsageAsync(CancellationToken ct) =>
        db.Set<TranslationAttempt>().GroupBy(x => new { x.Provider, x.Status }).Select(g => new ProviderUsage(
            g.Key.Provider, g.Key.Status, g.Count(), g.Sum(x => (long)x.Characters),
            g.Sum(x => x.CostUsd), g.Average(x => x.DurationMs))).ToListAsync(ct);

    public async Task<TranslationPage> SearchAsync(TranslationSearch search, CancellationToken ct)
    {
        var (q, source, target, provider, type, contentType, from, until, sort, page) = search;
        var query = db.TranslationEntries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => x.SourceText.Contains(q) || x.TranslatedText.Contains(q));
        if (source != null) query = query.Where(x => x.SourceLanguage == source);
        if (target != null) query = query.Where(x => x.TargetLanguage == target);
        if (provider != null) query = query.Where(x => x.Provider == provider);
        if (type == TranslationAdminOptions.Standard) query = query.Where(x => x.UserId == Guid.Empty);
        if (type == TranslationAdminOptions.Private) query = query.Where(x => x.UserId != Guid.Empty);
        if (contentType != null) query = query.Where(x => x.ContentType == contentType);
        if (from != null) query = query.Where(x => x.CreatedAtUtc >= from);
        if (until != null) query = query.Where(x => x.CreatedAtUtc < until);
        var count = await query.CountAsync(ct);
        var ordered = sort switch { TranslationAdminOptions.ByText => query.OrderBy(x => x.SourceText), TranslationAdminOptions.Oldest => query.OrderBy(x => x.CreatedAtUtc),
            _ => query.OrderByDescending(x => x.CreatedAtUtc) };
        var pageSize = TranslationAdminValidator.Options.PageSize;
        var items = await ordered.ThenBy(x => x.Id).Skip((Math.Clamp(page ?? 1, 1, 1000000) - 1) * pageSize).Take(pageSize)
            .Select(x => new TranslationRow(x.Id, x.SourceText, x.TranslatedText, x.SourceLanguage, x.TargetLanguage,
                x.Context, x.Provider, x.Model, x.LevelCode, x.InstructionLocale, x.Revision, x.IsManual,
                x.CreatedAtUtc, x.UpdatedAtUtc, x.UserId == Guid.Empty)).ToListAsync(ct);
        return new(items, count);
    }

    public Task<TranslationEntry?> LoadAsync(Guid id, CancellationToken ct) =>
        db.TranslationEntries.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<string?> GetHistoryAsync(Guid id, CancellationToken ct) =>
        db.TranslationEntries.Where(x => x.Id == id).Select(x => x.ChangeHistoryJson).FirstOrDefaultAsync(ct);

    public Task<string?> GetProviderHistoryAsync(string name, CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().AsNoTracking()
            .Where(x => x.Name == name)
            .Select(x => x.PolicyHistoryJson)
            .FirstOrDefaultAsync(ct);

    public async Task<ProviderUpdateResult> UpdateProviderAsync(TranslationProviderUpdate input, Guid actor, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var config = await db.Set<TranslationProviderSettings>().FindAsync([input.Name], ct);
        if (config is null) return ProviderUpdateResult.Missing;
        var current = TranslationProviderConfiguration.From(config);
        if (input.PolicyRevision != Guid.Empty && input.PolicyRevision != config.PolicyRevision)
            return ProviderUpdateResult.Conflict;
        if (input.Original is { } original && !original.SettingsEqual(current))
            return ProviderUpdateResult.Conflict;

        config.RecordPolicyChange(actor, nowUtc, new
        {
            current.Name, current.Enabled, current.AllowFallback, current.Endpoint, current.Priority,
            current.TimeoutSeconds, current.RetryCount, current.RequestsPerMinute,
            current.CircuitFailures, current.CircuitSeconds, current.Languages,
            current.Region, current.MonthlyCharacterLimit, current.PricePerMillion
        });
        config.Enabled = input.Enabled;
        config.AllowFallback = input.AllowFallback;
        config.Endpoint = input.Endpoint;
        config.Priority = input.Priority;
        config.TimeoutSeconds = input.TimeoutSeconds;
        config.RetryCount = input.RetryCount;
        config.RequestsPerMinute = input.RequestsPerMinute;
        config.CircuitFailures = input.CircuitFailures;
        config.CircuitSeconds = input.CircuitSeconds;
        config.Languages = input.Languages;
        config.Region = input.Region;
        config.MonthlyCharacterLimit = input.MonthlyCharacterLimit;
        config.PricePerMillion = input.PricePerMillion;
        return ProviderUpdateResult.Updated;
    }

    public async Task<ProviderUpdateResult> RollbackProviderAsync(string name, Guid expectedPolicyRevision, Guid targetRevision,
        Guid actor, DateTimeOffset nowUtc, Func<string, string, bool> isEndpointAllowed, CancellationToken ct)
    {
        var config = await db.Set<TranslationProviderSettings>().FindAsync([name], ct);
        if (config is null) return ProviderUpdateResult.Missing;
        if (expectedPolicyRevision != Guid.Empty && expectedPolicyRevision != config.PolicyRevision)
            return ProviderUpdateResult.Conflict;

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(config.PolicyHistoryJson) ? "[]" : config.PolicyHistoryJson);
        JsonElement? matched = null;
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.TryGetProperty("revision", out var revProp) && revProp.TryGetGuid(out var rev) && rev == targetRevision &&
                item.TryGetProperty("settings", out var settingsEl))
            {
                matched = settingsEl;
                break;
            }
        }
        if (matched is not { } snap) return ProviderUpdateResult.Invalid;

        var snapshot = JsonSerializer.Deserialize<ProviderPolicySnapshot>(snap.GetRawText(),
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true });
        if (snapshot is null) return ProviderUpdateResult.Invalid;
        var candidate = snapshot.ToConfiguration(name);
        if (TranslationAdminValidator.InvalidProvider(name, candidate) || !isEndpointAllowed(candidate.Endpoint, candidate.Region))
            return ProviderUpdateResult.Invalid;

        var current = TranslationProviderConfiguration.From(config);
        config.RecordPolicyChange(actor, nowUtc, new
        {
            current.Name, current.Enabled, current.AllowFallback, current.Endpoint, current.Priority,
            current.TimeoutSeconds, current.RetryCount, current.RequestsPerMinute,
            current.CircuitFailures, current.CircuitSeconds, current.Languages,
            current.Region, current.MonthlyCharacterLimit, current.PricePerMillion
        });
        config.Enabled = candidate.Enabled;
        config.AllowFallback = candidate.AllowFallback;
        config.Endpoint = candidate.Endpoint;
        config.Priority = candidate.Priority;
        config.TimeoutSeconds = candidate.TimeoutSeconds;
        config.RetryCount = candidate.RetryCount;
        config.RequestsPerMinute = candidate.RequestsPerMinute;
        config.CircuitFailures = candidate.CircuitFailures;
        config.CircuitSeconds = candidate.CircuitSeconds;
        config.Languages = candidate.Languages;
        config.Region = candidate.Region;
        config.MonthlyCharacterLimit = candidate.MonthlyCharacterLimit;
        config.PricePerMillion = candidate.PricePerMillion;
        return ProviderUpdateResult.Updated;
    }

    public void Add(TranslationEntry entry) => db.Add(entry);
    public void Remove(TranslationEntry entry) => db.Remove(entry);
    public async Task<bool> TrySaveAsync(TranslationChangeAudit change, CancellationToken ct)
    {
        db.OutboxMessages.Add(new OutboxMessage {
            Type = nameof(TranslationChangeAudit), PayloadJson = JsonSerializer.Serialize(change), OccurredAtUtc = DateTimeOffset.UtcNow
        });
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task DeleteGuestEntriesAsync(Guid owner, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            await db.Set<TranslationAttempt>().Where(x => x.UserId == owner)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.UserId, (Guid?)null), token);
            await db.TranslationEntries.Where(x => x.UserId == owner).ExecuteDeleteAsync(token);
            await transaction.CommitAsync(token);
        }, ct);

    private sealed record ProviderPolicySnapshot(
        bool Enabled,
        bool AllowFallback,
        string Endpoint,
        int Priority,
        int TimeoutSeconds,
        int RetryCount,
        int RequestsPerMinute,
        int CircuitFailures,
        int CircuitSeconds,
        string Languages,
        string Region,
        long MonthlyCharacterLimit,
        decimal PricePerMillion)
    {
        public TranslationProviderConfiguration ToConfiguration(string name) => new()
        {
            Name = name,
            Enabled = Enabled,
            AllowFallback = AllowFallback,
            Endpoint = Endpoint ?? "",
            Priority = Priority,
            TimeoutSeconds = TimeoutSeconds,
            RetryCount = RetryCount,
            RequestsPerMinute = RequestsPerMinute,
            CircuitFailures = CircuitFailures,
            CircuitSeconds = CircuitSeconds,
            Languages = Languages ?? "uk,en,es",
            Region = Region ?? "",
            MonthlyCharacterLimit = MonthlyCharacterLimit,
            PricePerMillion = PricePerMillion
        };
    }
}
