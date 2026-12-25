namespace LangLab.Translation.Contracts;

public sealed record TranslationProviderStatus(string Name, bool Enabled, bool Configured, string? LastStatus);

public interface ITranslationOperations
{
    Task<List<TranslationProviderStatus>> GetProviderStatusesAsync(CancellationToken ct);
}
