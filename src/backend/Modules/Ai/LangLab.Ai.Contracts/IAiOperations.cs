namespace LangLab.Ai.Contracts;

public sealed record TranslationProviderStatus(string Name, bool Enabled, bool Configured, string? LastStatus);
public interface IAiOperations
{
    Task<int> CountActiveKnowledgeChunksAsync(CancellationToken ct);
    Task<List<TranslationProviderStatus>> GetProviderStatusesAsync(CancellationToken ct);
}
