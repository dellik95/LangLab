using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationAdministrationFailures;

namespace LangLab.Ai.Application.Translation;

public sealed class SetTranslationProviderCommandHandler(ITranslationAdministrationStore admin,
    ITranslationEndpointPolicy endpoints)
{
    public async Task<CommandOutcome> HandleAsync(string name, TranslationProviderConfiguration input, Guid actor, string traceId, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidProvider(name, input) || !endpoints.IsAllowed(name, input.Endpoint)) return Invalid();
        if (!await admin.UpdateProviderAsync(input, ct)) return Missing();
        if (!await admin.TrySaveAsync(new(actor, "set-provider", name, traceId), ct)) return Conflict();
        return Success.Value;
    }
}
