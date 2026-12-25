using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class EditTranslationCommandHandler(TranslationRevisionEditor editor, IClock clock)
{
    public Task<CommandOutcome> HandleAsync(Guid id, TranslationChange change, Guid actor, string traceId, CancellationToken ct) =>
        editor.ApplyAsync(id, change.Revision, new(actor, "edit", id.ToString(), traceId), entry =>
        {
            if (!TranslationAdminValidator.ValidEdit(change.Text)) return Task.FromResult<CommandOutcome>(Invalid());
            var now = clock.UtcNow;
            entry.RecordRevision(actor, now);
            entry.Edit(change.Text!, now);
            return Task.FromResult<CommandOutcome>(Success.Value);
        }, ct);
}
