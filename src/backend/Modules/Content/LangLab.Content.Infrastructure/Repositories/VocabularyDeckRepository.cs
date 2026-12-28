using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.Decks;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class VocabularyDeckRepository(ContentDbContext dbContext) : IVocabularyDeckRepository
{
    public async Task<IReadOnlyList<VocabularyDeck>> ListDecksAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.VocabularyDecks
            .Include(d => d.Items)
            .Where(d => d.UserId == userId && d.TargetLanguage == targetLanguage)
            .OrderByDescending(d => d.IsPinned)
            .ThenByDescending(d => d.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<VocabularyDeck?> FindDeckByIdAsync(
        Guid deckId,
        CancellationToken cancellationToken = default) =>
        dbContext.VocabularyDecks
            .Include(d => d.Items)
            .SingleOrDefaultAsync(d => d.Id == deckId, cancellationToken);

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, locale, cancellationToken);

    public async Task<IReadOnlyList<UserWord>> FindUserWordsByIdsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> wordIds,
        CancellationToken cancellationToken = default)
    {
        if (wordIds.Count == 0)
        {
            return [];
        }

        return await dbContext.UserWords
            .Where(w => w.UserId == userId && wordIds.Contains(w.Id))
            .ToListAsync(cancellationToken);
    }

    public Task AddDeckAsync(VocabularyDeck deck, CancellationToken cancellationToken = default)
    {
        dbContext.VocabularyDecks.Add(deck);
        return Task.CompletedTask;
    }

    public Task RemoveDeckAsync(VocabularyDeck deck, CancellationToken cancellationToken = default)
    {
        dbContext.VocabularyDecks.Remove(deck);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
