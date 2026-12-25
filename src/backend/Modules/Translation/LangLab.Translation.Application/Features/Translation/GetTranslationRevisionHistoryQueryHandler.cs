namespace LangLab.Translation.Application.Features.Translation;

public sealed class GetTranslationRevisionHistoryQueryHandler(ITranslationAdministrationStore admin)
{
    public Task<string?> HandleAsync(Guid id, CancellationToken ct) =>
        admin.GetHistoryAsync(id, ct);
}
