using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class InvalidateTranslationCommandHandler(TranslationRevisionEditor editor, ITranslationAdministrationStore admin)
{
    public Task<CommandOutcome> HandleAsync(Guid id, Guid revision, Guid actor, string traceId, CancellationToken ct) =>
        editor.ApplyAsync(id, revision, new(actor, "invalidate", id.ToString(), traceId), entry =>
        {
            admin.Remove(entry);
            return Task.FromResult<CommandOutcome>(Success.Value);
        }, ct);
}
