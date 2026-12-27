namespace LangLab.Content.Domain.Entities;

public sealed class VocabularyDeckItem
{
    private VocabularyDeckItem() { }

    public Guid DeckId { get; private set; }
    public Guid UserWordId { get; private set; }
    public int Position { get; private set; }
    public DateTimeOffset AddedAtUtc { get; private set; }

    internal static VocabularyDeckItem Create(Guid deckId, Guid userWordId, int position, DateTimeOffset addedAtUtc) =>
        new()
        {
            DeckId = deckId,
            UserWordId = userWordId,
            Position = position,
            AddedAtUtc = addedAtUtc
        };
}
