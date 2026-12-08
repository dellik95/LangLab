using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class TranslationAdministrationHandler(ITranslationAdministrationStore admin, ITranslationStore store, ContextualTranslatorHandler handler, IClock clock)
{
    private static DomainFailure Missing() => new NotFoundFailure("translation.not_found", "Translation or provider not found.");
    private static DomainFailure Conflict() => new ConflictFailure("translation.conflict", "Translation already exists or its revision changed.");
    private static DomainFailure Invalid() => ValidationFailure.ForField("request", "Invalid translation administration request.");

    public async Task<IReadOnlyList<TranslationProviderConfiguration>> GetProvidersAsync(CancellationToken ct) =>
        (await store.GetProvidersAsync(ct)).Select(TranslationProviderConfiguration.From).ToArray();

    public async Task<CommandOutcome> SetProviderAsync(string name, TranslationProviderConfiguration input, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidProvider(name, input)) return Invalid();
        if (!await admin.UpdateProviderAsync(input, ct)) return Missing();
        if (!await admin.TrySaveAsync(ct)) return Conflict();
        return Success.Value;
    }

    public async Task<Outcome<Guid>> CreateStandardAsync(StandardTranslation input, string traceId, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidStandard(input)) return Invalid();
        var text = input.Text.Trim().Normalize();
        var key = TranslationIdentity.Create(text, input.SourceLanguage, input.TargetLanguage, input.InstructionLocale, input.LevelCode, "");
        await using var lease = await store.LockAsync(Guid.Empty, key, ct);
        if (await store.FindAsync(Guid.Empty, key, ct) != null) return Conflict();
        var now = clock.UtcNow;
        var entry = TranslationEntry.Create(Guid.Empty, Guid.NewGuid().ToString("N"), input.SourceLanguage, input.TargetLanguage,
            input.InstructionLocale, input.LevelCode, text, input.Translation, "{}", traceId, now);
        entry.SetOrigin(key, "", "Manual", "", "");
        entry.Edit(input.Translation, now);
        admin.Add(entry);
        if (!await admin.TrySaveAsync(ct)) return Conflict();
        return entry.Id;
    }

    public async Task<CommandOutcome> ChangeAsync(Guid id, string action, TranslationChange change, Guid actor, string traceId, CancellationToken ct)
    {
        var identity = await admin.GetOwnerAsync(id, ct);
        if (identity is null) return Missing();
        await using var lease = await store.LockAsync(identity.UserId, identity.IdentityKey ?? id.ToString(), ct);
        var entry = await admin.LoadAsync(id, ct);
        if (entry is null) return Missing();
        if (entry.Revision != change.Revision) return Conflict();
        var now = clock.UtcNow;
        switch (action)
        {
            case "edit" when TranslationAdminValidator.ValidEdit(change.Text):
                entry.RecordRevision(actor, now);
                entry.Edit(change.Text!, now);
                break;
            case "regenerate" when entry.IdentityKey != null:
                var request = new TranslateTextRequest(entry.SourceLanguage, entry.TargetLanguage, entry.SourceText, entry.LevelCode,
                    entry.Context, entry.InstructionLocale, Guid.NewGuid().ToString("N"));
                var outcome = await handler.GenerateAsync(actor, request, traceId, change.Provider, ct);
                if (outcome.Value is DomainFailure failure) return failure;
                entry.RecordRevision(actor, now);
                entry.Replace((TranslationEntry)outcome.Value!, now);
                break;
            case "invalidate":
                admin.Remove(entry);
                break;
            default: return Invalid();
        }
        if (!await admin.TrySaveAsync(ct)) return Conflict();
        return Success.Value;
    }
}
