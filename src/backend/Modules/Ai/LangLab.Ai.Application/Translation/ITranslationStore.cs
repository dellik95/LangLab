using LangLab.BuildingBlocks.Application.Abstractions;
using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Translation;

public static class TranslationIdentity
{
    public static string Create(params string[] fields) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fields)));
}

public interface ITranslationStore
{
    void Remember(Guid owner, string key, TranslationEntry entry);
    Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct);
    Task<GenerationTicket?> TryStartAsync(Guid owner, string key, CancellationToken ct);
    Task<bool> TryPublishAsync(GenerationTicket ticket, TranslationEntry entry, CancellationToken ct);
    Task AbandonAsync(GenerationTicket ticket);
    Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct);
}
