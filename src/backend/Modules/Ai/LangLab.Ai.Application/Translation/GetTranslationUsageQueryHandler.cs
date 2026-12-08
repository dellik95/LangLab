namespace LangLab.Ai.Application.Translation;

public sealed class GetTranslationUsageQueryHandler(ITranslationAdministrationStore admin)
{
    public Task<List<ProviderUsage>> HandleAsync(CancellationToken ct) =>
        admin.GetUsageAsync(ct);
}
