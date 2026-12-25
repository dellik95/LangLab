using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class LexemeCatalogRepository(ContentDbContext dbContext) : ILexemeCatalogRepository
{
    public Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.SearchLexemesAsync(dbContext, targetLanguage, query, limit, cancellationToken);

    public Task<Lexeme?> FindLexemeByNormalizedAsync(
        LanguageCode targetLanguage,
        string normalizedLemma,
        string partOfSpeech,
        CancellationToken cancellationToken = default) =>
        dbContext.Lexemes
            .Include(l => l.Translations)
            .SingleOrDefaultAsync(
                l => l.TargetLanguage == targetLanguage &&
                     l.NormalizedLemma == normalizedLemma &&
                     l.PartOfSpeech == partOfSpeech,
                cancellationToken);

    public Task AddLexemeAsync(Lexeme lexeme, CancellationToken cancellationToken = default)
    {
        dbContext.Lexemes.Add(lexeme);
        return Task.CompletedTask;
    }

    public Task<bool> LessonExistsAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        dbContext.Lessons.AsNoTracking().AnyAsync(l => l.Id == lessonId, cancellationToken);

    public Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetLessonLexemesAsync(dbContext, lessonId, cancellationToken);

    public async Task ReplaceLessonLexemesAsync(
        Guid lessonId,
        IReadOnlyList<(Guid LexemeId, string ContextExample)> items,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.LessonLexemes
            .Where(ll => ll.LessonId == lessonId)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            dbContext.LessonLexemes.RemoveRange(existing);
        }

        for (var i = 0; i < items.Count; i++)
        {
            dbContext.LessonLexemes.Add(LessonLexeme.Create(lessonId, items[i].LexemeId, i + 1, items[i].ContextExample));
        }
    }

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, locale, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
