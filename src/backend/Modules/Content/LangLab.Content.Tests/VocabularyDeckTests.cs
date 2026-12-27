using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.Decks;
using LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class VocabularyDeckTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Create_AddWords_FilterDictionary_And_AutoOrganize_WorksEndToEnd()
    {
        var userId = Guid.CreateVersion7();
        var lang = LanguageCode.FromTrusted("es");
        var w1 = CreateWord(userId, lang, "el café", "кава", "Café", "A1");
        var w2 = CreateWord(userId, lang, "la cuenta", "рахунок", "Café", "A1");
        var w3 = CreateWord(userId, lang, "el billete", "квиток", "Travel", "A1");

        var repo = new InMemoryDeckRepository([w1, w2, w3]);

        // 1. Create a custom Quizlet-style module with initial word w1
        var createHandler = new CreateDeckCommandHandler(repo);
        var createdOutcome = await createHandler.HandleAsync(
            userId,
            new CreateVocabularyDeckRequest("Кафе в Мадриді", "Корисні фрази для замовлення", "coffee", "warm", "es", [w1.Id]),
            "es",
            DefaultLocales.Ukrainian);

        var deck = Assert.IsType<VocabularyDeckDto>(createdOutcome.Value);
        Assert.Equal("Кафе в Мадриді", deck.Title);
        Assert.Equal("warm", deck.Color);
        Assert.Equal(1, deck.WordCount);
        Assert.Contains("el café", deck.PreviewWords);

        // 2. Add second word w2 to the module
        var addHandler = new AddWordsToDeckCommandHandler(repo);
        var addedOutcome = await addHandler.HandleAsync(userId, deck.Id, [w2.Id], DefaultLocales.Ukrainian);
        var updatedDeck = Assert.IsType<VocabularyDeckDto>(addedOutcome.Value);
        Assert.Equal(2, updatedDeck.WordCount);

        // 3. GetDecks shows 1 unassigned word (w3)
        var getDecksHandler = new GetDecksQueryHandler(repo);
        var decksList = await getDecksHandler.HandleAsync(userId, "es", DefaultLocales.Ukrainian);
        Assert.Single(decksList.Decks);
        Assert.Equal(3, decksList.TotalWordsCount);
        Assert.Equal(1, decksList.UnassignedWordsCount);

        // 4. Auto-organize creates a themed module for the remaining unassigned word (Travel)
        var autoHandler = new AutoOrganizeDecksCommandHandler(repo);
        var autoResult = await autoHandler.HandleAsync(userId, "es", DefaultLocales.Ukrainian);
        Assert.Equal(1, autoResult.CreatedDecksCount);
        Assert.Equal(1, autoResult.AssignedWordsCount);
        Assert.Equal(2, autoResult.Decks.Count);
        Assert.Contains(autoResult.Decks, d => d.Title == "Travel" && d.WordCount == 1);

        // 5. Update deck (pin + rename)
        var updateHandler = new UpdateDeckCommandHandler(repo);
        var renameOutcome = await updateHandler.HandleAsync(
            userId,
            deck.Id,
            new UpdateVocabularyDeckRequest(Title: "Кава й тапас", IsPinned: true),
            DefaultLocales.Ukrainian);
        var renamed = Assert.IsType<VocabularyDeckDto>(renameOutcome.Value);
        Assert.Equal("Кава й тапас", renamed.Title);
        Assert.True(renamed.IsPinned);

        // 6. Remove word from deck keeps word in dictionary
        var removeHandler = new RemoveWordFromDeckCommandHandler(repo);
        var removedOutcome = await removeHandler.HandleAsync(userId, deck.Id, w2.Id, DefaultLocales.Ukrainian);
        var afterRemove = Assert.IsType<VocabularyDeckDto>(removedOutcome.Value);
        Assert.Equal(1, afterRemove.WordCount);

        // 7. Delete deck succeeds and blocks other users
        var deleteHandler = new DeleteDeckCommandHandler(repo);
        var forbidden = await deleteHandler.HandleAsync(Guid.CreateVersion7(), deck.Id);
        var failure = Assert.IsType<DomainFailure>(forbidden.Value);
        Assert.IsType<ForbiddenFailure>(failure.Value);

        var deleted = await deleteHandler.HandleAsync(userId, deck.Id);
        Assert.IsType<Success>(deleted.Value);
        Assert.Single(repo.Decks);
    }

    private static UserWord CreateWord(Guid userId, LanguageCode lang, string lemma, string translation, string topic, string level)
    {
        var outcome = UserWord.Create(
            userId, lang, lemma, translation, null, topic, level, "noun", null,
            WordSourceType.Manual, null, null, Now, DefaultLocales.Ukrainian);
        return (UserWord)outcome.Value;
    }

    private sealed class InMemoryDeckRepository(List<UserWord> words) : IVocabularyDeckRepository
    {
        public List<VocabularyDeck> Decks { get; } = [];

        public Task<IReadOnlyList<VocabularyDeck>> ListDecksAsync(Guid userId, LanguageCode targetLanguage, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<VocabularyDeck>>(
                Decks.Where(d => d.UserId == userId && d.TargetLanguage == targetLanguage).ToList());

        public Task<VocabularyDeck?> FindDeckByIdAsync(Guid deckId, CancellationToken ct = default) =>
            Task.FromResult(Decks.SingleOrDefault(d => d.Id == deckId));

        public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(Guid userId, LanguageCode targetLanguage, string locale, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserWord>>(
                words.Where(w => w.UserId == userId && w.TargetLanguage == targetLanguage).ToList());

        public Task<IReadOnlyList<UserWord>> FindUserWordsByIdsAsync(Guid userId, IReadOnlyCollection<Guid> wordIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserWord>>(
                words.Where(w => w.UserId == userId && wordIds.Contains(w.Id)).ToList());

        public Task AddDeckAsync(VocabularyDeck deck, CancellationToken ct = default)
        {
            Decks.Add(deck);
            return Task.CompletedTask;
        }

        public Task RemoveDeckAsync(VocabularyDeck deck, CancellationToken ct = default)
        {
            Decks.Remove(deck);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
