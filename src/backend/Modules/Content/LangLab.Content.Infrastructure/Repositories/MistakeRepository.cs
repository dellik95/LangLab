using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Mistakes;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class MistakeRepository(ContentDbContext dbContext) : IMistakeRepository
{
    public Task<UserMistake?> FindAsync(
        Guid userId,
        LanguageCode targetLanguage,
        MistakeSourceType sourceType,
        Guid sourceId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserMistakes.FirstOrDefaultAsync(
            m => m.UserId == userId
                 && m.TargetLanguage == targetLanguage
                 && m.SourceType == sourceType
                 && m.SourceId == sourceId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<UserMistake>> GetActiveByUserAndLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.UserMistakes
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.TargetLanguage == targetLanguage && m.MasteredAtUtc == null)
            .OrderByDescending(m => m.WrongCount)
            .ThenByDescending(m => m.LastMistakeAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountActiveAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserMistakes.CountAsync(
            m => m.UserId == userId && m.TargetLanguage == targetLanguage && m.MasteredAtUtc == null,
            cancellationToken);
    }

    public Task<int> CountMasteredAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default)
    {
        return dbContext.UserMistakes.CountAsync(
            m => m.UserId == userId && m.TargetLanguage == targetLanguage && m.MasteredAtUtc != null,
            cancellationToken);
    }

    public Task AddAsync(UserMistake mistake, CancellationToken cancellationToken = default)
    {
        dbContext.UserMistakes.Add(mistake);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
