using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationAdministrationFailures;

namespace LangLab.Ai.Application.Translation;

public sealed class CreateStandardTranslationCommandHandler(
    ITranslationAdministrationStore admin,
    ITranslationStore store,
    IClock clock)
{
    public async Task<Outcome<Guid>> HandleAsync(StandardTranslation input, string traceId, Guid actor, CancellationToken ct)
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
        if (!await admin.TrySaveAsync(new(actor, "create-standard", entry.Id.ToString(), traceId), ct)) return Conflict();
        return entry.Id;
    }
}
