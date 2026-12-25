using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class PersonalDictionaryRepository(ContentDbContext dbContext) : IPersonalDictionaryRepository
{
    public Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.SearchLexemesAsync(dbContext, targetLanguage, query, limit, cancellationToken);

    public Task<Lexeme?> FindLexemeByIdAsync(Guid lexemeId, CancellationToken cancellationToken = default) =>
        dbContext.Lexemes
            .Include(l => l.Translations)
            .Include(l => l.LessonLinks)
            .SingleOrDefaultAsync(l => l.Id == lexemeId, cancellationToken);

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, locale, cancellationToken);

    public Task<UserWord?> FindUserWordByIdAsync(Guid userWordId, CancellationToken cancellationToken = default) =>
        VocabularyQueries.FindUserWordByIdAsync(dbContext, userWordId, cancellationToken);

    public Task<UserWord?> FindUserWordByLexemeAsync(Guid userId, Guid lexemeId, string locale, CancellationToken cancellationToken = default) =>
        dbContext.UserWords
            .Include(w => w.ReviewState)
            .SingleOrDefaultAsync(w => w.UserId == userId && w.LexemeId == lexemeId && w.InstructionLocale == locale, cancellationToken);

    public Task AddUserWordAsync(UserWord word, CancellationToken cancellationToken = default)
    {
        dbContext.UserWords.Add(word);
        return Task.CompletedTask;
    }

    public Task RemoveUserWordAsync(UserWord word, CancellationToken cancellationToken = default)
    {
        dbContext.UserWords.Remove(word);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
