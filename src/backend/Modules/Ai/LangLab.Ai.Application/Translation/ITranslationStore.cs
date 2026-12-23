using LangLab.BuildingBlocks.Application.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Translation;

public static class TranslationIdentity
{
    // Editorial keys stay stable across model upgrades and NMT priority changes.
    public static string Standard(string text, string source, string target, string locale) =>
        Create("standard-v2", text, source, target, locale);

    public static string Create(params string[] fields) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fields)));
}

public interface ITranslationStore
{
    void Remember(Guid owner, string key, TranslationEntry entry);
    Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct, string? standardKey = null);
    Task<TranslationEntry?> FindByRequestIdAsync(Guid owner, string requestId, CancellationToken ct) => Task.FromResult<TranslationEntry?>(null);
    Task<GenerationTicket?> TryStartAsync(Guid owner, string key, CancellationToken ct);
    Task<bool> TryPublishAsync(GenerationTicket ticket, TranslationEntry entry, CancellationToken ct);
    Task AbandonAsync(GenerationTicket ticket);
    Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct);
}
