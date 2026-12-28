using LangLab.Translation.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;
using LangLab.Identity.Contracts;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class TranslationRevisionEditor(ITranslationAdministrationStore admin)
{
    public Task<CommandOutcome> RejectUnsupportedActionAsync(Guid id, Guid revision, CancellationToken ct) =>
        ApplyAsync(id, revision, null, _ => Task.FromResult<CommandOutcome>(Invalid()), ct);

    internal async Task<CommandOutcome> ApplyAsync(Guid id, Guid revision, TranslationChangeAudit? audit, Func<TranslationEntry, Task<CommandOutcome>> update, CancellationToken ct)
    {
        var entry = await admin.LoadAsync(id, ct);
        if (entry is null) return Missing();
        if (entry.Revision != revision) return Conflict();

        var outcome = await update(entry);
        if (outcome.Value is DomainFailure) return outcome;
        if (!await admin.TrySaveAsync(audit ?? throw new InvalidOperationException("Missing change audit."), ct)) return Conflict();
        return Success.Value;
    }
}
