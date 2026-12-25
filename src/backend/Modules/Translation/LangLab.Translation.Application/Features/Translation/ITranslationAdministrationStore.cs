using LangLab.Translation.Domain.Entities;
using LangLab.Identity.Contracts;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record TranslationSearch(string? Q, string? Source, string? Target, string? Provider, string? Type,
    string? ContentType, DateTimeOffset? From, DateTimeOffset? Until, string? Sort, int? Page);
public sealed record TranslationRow(Guid Id, string SourceText, string TranslatedText, string SourceLanguage, string TargetLanguage,
    string Context, string Provider, string Model, string LevelCode, string InstructionLocale, Guid Revision, bool IsManual,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? UpdatedAtUtc, bool Standard);
public sealed record TranslationPage(List<TranslationRow> Items, int Count);
public sealed record ProviderUsage(string Provider, string Status, int Requests, long Characters, decimal CostUsd, double LatencyMs);
public sealed record TranslationPolicyRollbackRequest(Guid PolicyRevision, Guid TargetRevision);

public enum ProviderUpdateResult { Updated, Missing, Conflict, Invalid }

public interface ITranslationAdministrationStore
{
    Task<List<ProviderUsage>> GetUsageAsync(CancellationToken ct);
    Task<TranslationPage> SearchAsync(TranslationSearch search, CancellationToken ct);
    Task<string?> GetHistoryAsync(Guid id, CancellationToken ct);
    Task<string?> GetProviderHistoryAsync(string name, CancellationToken ct);
    Task<TranslationEntry?> LoadAsync(Guid id, CancellationToken ct);
    Task<ProviderUpdateResult> UpdateProviderAsync(TranslationProviderUpdate input, Guid actor, DateTimeOffset nowUtc, CancellationToken ct);
    Task<ProviderUpdateResult> RollbackProviderAsync(string name, Guid expectedPolicyRevision, Guid targetRevision,
        Guid actor, DateTimeOffset nowUtc, Func<string, string, bool> isEndpointAllowed, CancellationToken ct);
    void Add(TranslationEntry entry);
    void Remove(TranslationEntry entry);
    Task<bool> TrySaveAsync(TranslationChangeAudit change, CancellationToken ct);
    Task DeleteGuestEntriesAsync(Guid owner, CancellationToken ct);
}
