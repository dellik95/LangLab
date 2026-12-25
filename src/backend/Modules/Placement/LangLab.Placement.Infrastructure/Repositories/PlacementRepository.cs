using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Placement.Application.Features.Placement;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Domain.Enums;
using LangLab.Placement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Placement.Infrastructure.Repositories;

public sealed class PlacementRepository(PlacementDbContext dbContext) : IPlacementRepository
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
