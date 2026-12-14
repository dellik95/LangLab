using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Vocabulary;

namespace LangLab.Content.Domain.Entities;

public sealed class LessonLexeme : Entity<Guid>
{
    private LessonLexeme() { }

    public Guid LessonId { get; private set; }
    public Guid LexemeId { get; private set; }
    public int Position { get; private set; } = 1;
    public string ContextExample { get; private set; } = string.Empty;

    public static LessonLexeme Create(Guid lessonId, Guid lexemeId, int position, string contextExample) => new()
    {
        Id = Guid.CreateVersion7(),
        LessonId = lessonId,
        LexemeId = lexemeId,
        Position = Math.Max(1, position),
        ContextExample = (contextExample ?? string.Empty).Trim()
    };
}
