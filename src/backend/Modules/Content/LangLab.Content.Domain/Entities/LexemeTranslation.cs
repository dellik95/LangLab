using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class LexemeTranslation : Entity<Guid>
{
    private LexemeTranslation() { }

    public Guid LexemeId { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string Translation { get; private set; } = string.Empty;
    public string? Notes { get; private set; }

    public static LexemeTranslation Create(Guid lexemeId, string instructionLocale, string translation, string? notes = null) => new()
    {
        Id = Guid.CreateVersion7(),
        LexemeId = lexemeId,
        InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
        Translation = translation.Trim(),
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
    };

    public void Update(string translation, string? notes)
    {
        Translation = translation.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}
