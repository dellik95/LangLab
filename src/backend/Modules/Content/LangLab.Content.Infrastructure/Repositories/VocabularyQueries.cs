using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

internal static class VocabularyQueries
{
    internal static async Task<IReadOnlyList<Lexeme>> SearchLexemesAsync(ContentDbContext dbContext,
        LanguageCode targetLanguage,
        string? query,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var q = dbContext.Lexemes
            .AsNoTracking()
            .Include(l => l.Translations)
            .Include(l => l.LessonLinks)
            .Where(l => l.TargetLanguage == targetLanguage);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToUpperInvariant();
            q = q.Where(l =>
                l.Lemma.ToUpper().Contains(term) ||
                l.NormalizedLemma.ToUpper().Contains(term) ||
                l.Translations.Any(t => t.Translation.ToUpper().Contains(term)));
        }

        return await q
            .OrderBy(l => l.LevelCode)
            .ThenBy(l => l.Lemma)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    internal static async Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(ContentDbContext dbContext,
        Guid lessonId,
        CancellationToken cancellationToken = default)
    {
        var links = await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => ll.LessonId == lessonId)
            .OrderBy(ll => ll.Position)
            .ToListAsync(cancellationToken);

        if (links.Count == 0) return [];

        var lexemeIds = links.Select(l => l.LexemeId).Distinct().ToArray();
        var lexemes = await dbContext.Lexemes
            .AsNoTracking()
            .Include(l => l.Translations)
            .Where(l => lexemeIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        return links
            .Where(link => lexemes.ContainsKey(link.LexemeId))
            .Select(link => (link, lexemes[link.LexemeId]))
            .ToArray();
    }

    internal static async Task<IReadOnlyList<UserWord>> GetUserWordsAsync(ContentDbContext dbContext,
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        await dbContext.UserWords
            .AsNoTracking()
            .Include(w => w.ReviewState)
            .Include(w => w.DeckLinks)
            .Where(w => w.UserId == userId && w.TargetLanguage == targetLanguage && w.InstructionLocale == locale)
            .OrderByDescending(w => w.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    internal static Task<UserWord?> FindUserWordByIdAsync(ContentDbContext dbContext, Guid userWordId, CancellationToken cancellationToken = default) =>
        dbContext.UserWords
            .Include(w => w.ReviewState)
            .Include(w => w.DeckLinks)
            .SingleOrDefaultAsync(w => w.Id == userWordId, cancellationToken);
}
