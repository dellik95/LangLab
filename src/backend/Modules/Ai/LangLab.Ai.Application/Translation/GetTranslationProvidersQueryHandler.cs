
namespace LangLab.Ai.Application.Translation;

public sealed class GetTranslationProvidersQueryHandler(ITranslationStore store)
{
    public async Task<IReadOnlyList<TranslationProviderConfiguration>> HandleAsync(CancellationToken ct) =>
        (await store.GetProvidersAsync(ct)).Select(TranslationProviderConfiguration.From).ToArray();
}
