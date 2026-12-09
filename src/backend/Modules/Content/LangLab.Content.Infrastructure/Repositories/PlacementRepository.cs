using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Placement;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class PlacementRepository(ContentDbContext dbContext) : IPlacementRepository
{
    public async Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.PlacementAttempts
            .Include(a => a.Answers)
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<PlacementAttempt?> FindLatestActiveAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.PlacementAttempts
            .Include(a => a.Answers)
            .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage && a.Status == PlacementAttemptStatus.InProgress)
            .OrderByDescending(a => a.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PlacementAttempt?> FindLatestAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.PlacementAttempts
            .AsNoTracking()
            .Include(a => a.Answers)
            .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage)
            .OrderByDescending(a => a.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default) =>
        await dbContext.PlacementAttempts.AddAsync(attempt, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.SaveChangesAsync(cancellationToken);
}
