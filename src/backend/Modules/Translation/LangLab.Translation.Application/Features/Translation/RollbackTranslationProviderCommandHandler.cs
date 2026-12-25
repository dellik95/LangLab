using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class RollbackTranslationProviderCommandHandler(
    ITranslationAdministrationStore admin,
    ITranslationEndpointPolicy endpoints,
    IClock clock)
{
    public async Task<CommandOutcome> HandleAsync(string name, TranslationPolicyRollbackRequest input,
        Guid actor, string traceId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name) || input.TargetRevision == Guid.Empty) return Invalid();
        var result = await admin.RollbackProviderAsync(name, input.PolicyRevision, input.TargetRevision, actor, clock.UtcNow,
            (endpoint, region) => endpoints.IsAllowed(name, endpoint, region), ct);
        if (result == ProviderUpdateResult.Missing) return Missing();
        if (result == ProviderUpdateResult.Conflict) return Conflict();
        if (result == ProviderUpdateResult.Invalid) return Invalid();
        if (!await admin.TrySaveAsync(new(actor, "rollback-provider", name, traceId), ct)) return Conflict();
        return Success.Value;
    }
}
