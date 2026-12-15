using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class LexemeLookupRepository(ContentDbContext dbContext) : ILexemeLookupRepository
{
    public Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.SearchLexemesAsync(dbContext, targetLanguage, query, limit, cancellationToken);

    public Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetLessonLexemesAsync(dbContext, lessonId, cancellationToken);

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, cancellationToken);
}
