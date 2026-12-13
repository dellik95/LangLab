using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class GrammarExample : Entity<Guid>
{
    private GrammarExample() { }

    public Guid GrammarTopicId { get; private set; }
    public string TargetText { get; private set; } = string.Empty;
    public string TranslationUk { get; private set; } = string.Empty;
    public string TranslationEn { get; private set; } = string.Empty;
    public string? NoteUk { get; private set; }
    public string? NoteEn { get; private set; }
    public int Position { get; private set; } = 1;

    public static GrammarExample Create(
        Guid grammarTopicId,
        string targetText,
        string translationUk,
        string translationEn,
        string? noteUk,
        string? noteEn,
        int position) => new()
    {
        Id = Guid.CreateVersion7(),
        GrammarTopicId = grammarTopicId,
        TargetText = targetText.Trim(),
        TranslationUk = translationUk.Trim(),
        TranslationEn = translationEn.Trim(),
        NoteUk = string.IsNullOrWhiteSpace(noteUk) ? null : noteUk.Trim(),
        NoteEn = string.IsNullOrWhiteSpace(noteEn) ? null : noteEn.Trim(),
        Position = Math.Max(1, position)
    };
}
