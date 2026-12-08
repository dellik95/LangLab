using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationAdministrationFailures;

namespace LangLab.Ai.Application.Translation;

public sealed class EditTranslationCommandHandler(TranslationRevisionEditor editor, IClock clock)
{
    public Task<CommandOutcome> HandleAsync(Guid id, TranslationChange change, Guid actor, CancellationToken ct) =>
        editor.ApplyAsync(id, change.Revision, entry =>
        {
            if (!TranslationAdminValidator.ValidEdit(change.Text)) return Task.FromResult<CommandOutcome>(Invalid());
            var now = clock.UtcNow;
            entry.RecordRevision(actor, now);
            entry.Edit(change.Text!, now);
            return Task.FromResult<CommandOutcome>(Success.Value);
        }, ct);
}
