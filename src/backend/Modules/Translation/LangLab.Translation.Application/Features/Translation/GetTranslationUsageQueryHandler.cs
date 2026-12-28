namespace LangLab.Translation.Application.Features.Translation;

public sealed class GetTranslationUsageQueryHandler(ITranslationAdministrationStore admin)
{
    public Task<List<ProviderUsage>> HandleAsync(CancellationToken ct) =>
        admin.GetUsageAsync(ct);
}
