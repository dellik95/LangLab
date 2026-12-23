namespace LangLab.Ai.Application.Translation;

public sealed class GetTranslationProviderHistoryQueryHandler(ITranslationAdministrationStore admin)
{
    public Task<string?> HandleAsync(string name, CancellationToken ct) =>
        admin.GetProviderHistoryAsync(name, ct);
}
