using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationAdministrationFailures;

namespace LangLab.Ai.Application.Translation;

public sealed class SetTranslationProviderCommandHandler(ITranslationAdministrationStore admin)
{
    public async Task<CommandOutcome> HandleAsync(string name, TranslationProviderConfiguration input, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidProvider(name, input)) return Invalid();
        if (!await admin.UpdateProviderAsync(input, ct)) return Missing();
        if (!await admin.TrySaveAsync(ct)) return Conflict();
        return Success.Value;
    }
}
