using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class SetTranslationProviderCommandHandler(
    ITranslationAdministrationStore admin,
    ITranslationEndpointPolicy endpoints,
    IClock clock)
{
    public async Task<CommandOutcome> HandleAsync(string name, TranslationProviderUpdate input, Guid actor, string traceId, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidProvider(name, input)) return Invalid();
        if (!endpoints.IsAllowed(name, input.Endpoint, input.Region))
            return (DomainFailure)ValidationFailure.ForField("endpoint", "Unsupported translation endpoint or region.");
        var result = await admin.UpdateProviderAsync(input, actor, clock.UtcNow, ct);
        if (result == ProviderUpdateResult.Missing) return Missing();
        if (result == ProviderUpdateResult.Conflict) return Conflict();
        if (!await admin.TrySaveAsync(new(actor, "set-provider", name, traceId), ct)) return Conflict();
        return Success.Value;
    }
}
