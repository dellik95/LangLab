using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Grammar;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class GrammarRepository(ContentDbContext dbContext) : IGrammarRepository
{
    public async Task<IReadOnlyList<GrammarTopic>> ListPublishedAsync(
        LanguageCode targetLanguage,
        string? levelCode = null,
        string? category = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.GrammarTopics
            .AsNoTracking()
            .Include(t => t.Examples)
            .Include(t => t.ExerciseLinks)
            .Where(t => t.TargetLanguage == targetLanguage && t.Status == PublicationStatus.Published);

        if (!string.IsNullOrWhiteSpace(levelCode))
        {
            var lvl = levelCode.Trim().ToUpperInvariant();
            query = query.Where(t => t.LevelCode == lvl);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = query.Where(t => t.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.TitleUk.Contains(term) ||
                t.TitleEn.Contains(term) ||
                t.SummaryUk.Contains(term) ||
                t.SummaryEn.Contains(term));
        }

        return await query
            .OrderBy(t => t.LevelCode)
            .ThenBy(t => t.Position)
            .ToListAsync(cancellationToken);
    }

    public async Task<GrammarTopic?> FindBySlugAsync(
        LanguageCode targetLanguage,
        string slug,
        bool includeDrafts = false,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.GrammarTopics
            .Include(t => t.Examples)
            .Include(t => t.ExerciseLinks)
            .Where(t => t.TargetLanguage == targetLanguage && t.Slug == slug);

        if (!includeDrafts)
        {
            query = query.Where(t => t.Status == PublicationStatus.Published);
        }

        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<GrammarTopic?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.GrammarTopics
            .Include(t => t.Examples)
            .Include(t => t.ExerciseLinks)
            .SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<bool> SlugExistsAsync(
        LanguageCode targetLanguage,
        string slug,
        CancellationToken cancellationToken = default) =>
        await dbContext.GrammarTopics
            .AsNoTracking()
            .AnyAsync(t => t.TargetLanguage == targetLanguage && t.Slug == slug, cancellationToken);

    public async Task AddAsync(GrammarTopic topic, CancellationToken cancellationToken = default) =>
        await dbContext.GrammarTopics.AddAsync(topic, cancellationToken);

    public Task DeleteAsync(GrammarTopic topic, CancellationToken cancellationToken = default)
    {
        dbContext.GrammarTopics.Remove(topic);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.SaveChangesAsync(cancellationToken);
}
