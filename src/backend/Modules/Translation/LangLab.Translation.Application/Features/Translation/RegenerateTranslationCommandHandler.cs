using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Domain.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class RegenerateTranslationCommandHandler(TranslationRevisionEditor editor, TranslationGeneration generator, IClock clock)
{
    public Task<CommandOutcome> HandleAsync(Guid id, TranslationChange change, Guid actor, string traceId, CancellationToken ct) =>
        editor.ApplyAsync(id, change.Revision, new(actor, "regenerate", id.ToString(), traceId), async entry =>
        {
            var operation = entry.UserId == Guid.Empty ? TranslationOperations.Plain : entry.Operation;
            if (entry.IdentityKey is null || operation is null ||
                (change.Provider is not null && (operation == TranslationOperations.Plain) == (change.Provider == TranslationProviderNames.Ai)))
                return Invalid();
            var request = new TranslateTextRequest(entry.SourceLanguage, entry.TargetLanguage, entry.SourceText, entry.LevelCode,
                entry.Context, entry.InstructionLocale, Guid.NewGuid().ToString("N"), operation);
            var now = clock.UtcNow;
            var outcome = await generator.GenerateAsync(actor, request, traceId, change.Provider, ct);
            if (outcome.Value is DomainFailure failure) return failure;
            entry.RecordRevision(actor, now);
            entry.Replace((TranslationEntry)outcome.Value!, now);
            return Success.Value;
        }, ct);
}
