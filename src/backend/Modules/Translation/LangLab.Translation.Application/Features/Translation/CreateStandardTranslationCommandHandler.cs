using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Translation.Application.Features.Translation.TranslationAdministrationFailures;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class CreateStandardTranslationCommandHandler(
    ITranslationAdministrationStore admin,
    ITranslationStore store,
    IClock clock)
{
    public async Task<Outcome<Guid>> HandleAsync(StandardTranslation input, string traceId, Guid actor, CancellationToken ct)
    {
        if (TranslationAdminValidator.InvalidStandard(input)) return Invalid();
        var text = input.Text.Trim().Normalize();
        var key = TranslationIdentity.Standard(text, input.SourceLanguage, input.TargetLanguage, input.InstructionLocale);
        if (await store.FindAsync(Guid.Empty, key, ct) != null) return Conflict();
        var now = clock.UtcNow;
        var entry = TranslationEntry.Create(Guid.Empty, Guid.NewGuid().ToString("N"), input.SourceLanguage, input.TargetLanguage,
            input.InstructionLocale, input.LevelCode, text, input.Translation, "{}", traceId, now);
        entry.SetOrigin(key, "", "Manual", "", "", TranslationOperations.Plain);
        entry.Edit(input.Translation, now);
        admin.Add(entry);
        if (!await admin.TrySaveAsync(new(actor, "create-standard", entry.Id.ToString(), traceId), ct)) return Conflict();
        return entry.Id;
    }
}
