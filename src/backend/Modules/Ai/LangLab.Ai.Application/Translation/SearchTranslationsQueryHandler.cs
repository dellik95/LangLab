namespace LangLab.Ai.Application.Translation;

public sealed class SearchTranslationsQueryHandler(ITranslationAdministrationStore admin)
{
    public Task<TranslationPage> HandleAsync(TranslationSearch search, CancellationToken ct) =>
        admin.SearchAsync(search, ct);
}
