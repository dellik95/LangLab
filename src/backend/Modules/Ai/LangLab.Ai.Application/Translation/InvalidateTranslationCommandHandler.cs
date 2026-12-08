using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class InvalidateTranslationCommandHandler(TranslationRevisionEditor editor, ITranslationAdministrationStore admin)
{
    public Task<CommandOutcome> HandleAsync(Guid id, Guid revision, CancellationToken ct) =>
        editor.ApplyAsync(id, revision, entry =>
        {
            admin.Remove(entry);
            return Task.FromResult<CommandOutcome>(Success.Value);
        }, ct);
}
