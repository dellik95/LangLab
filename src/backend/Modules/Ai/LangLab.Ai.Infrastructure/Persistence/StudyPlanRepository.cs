using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class StudyPlanRepository(AiDbContext dbContext) : IStudyPlanRepository
{
    public Task<StudyPlan?> GetActivePlanAsync(
        Guid ownerId,
        string targetLanguage,
        CancellationToken cancellationToken = default) =>
        dbContext.StudyPlans
            .Include(p => p.Items)
            .Where(p => p.OwnerUserId == ownerId
                && p.TargetLanguage == targetLanguage
                && p.State == StudyPlanState.Active)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<StudyPlan?> GetLatestDraftPlanAsync(
        Guid ownerId,
        string targetLanguage,
        CancellationToken cancellationToken = default) =>
        dbContext.StudyPlans
            .Include(p => p.Items)
            .Where(p => p.OwnerUserId == ownerId
                && p.TargetLanguage == targetLanguage
                && p.State == StudyPlanState.Draft)
            .OrderByDescending(p => p.Version)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<StudyPlan?> FindPlanByIdAsync(
        Guid planId,
        bool includeItems,
        CancellationToken cancellationToken = default)
    {
        IQueryable<StudyPlan> query = dbContext.StudyPlans;
        if (includeItems)
        {
            query = query.Include(p => p.Items);
        }

        return query.FirstOrDefaultAsync(p => p.Id == planId, cancellationToken);
    }

    public async Task<(StudyPlan Plan, StudyPlanItem Item)?> FindPlanItemByIdAsync(
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var item = await dbContext.StudyPlanItems
            .FirstOrDefaultAsync(i => i.Id == itemId, cancellationToken);

        if (item is null)
        {
            return null;
        }

        var plan = await dbContext.StudyPlans
            .FirstOrDefaultAsync(p => p.Id == item.StudyPlanId, cancellationToken);

        return plan is null ? null : (plan, item);
    }

    public async Task<int> GetLatestVersionAsync(
        Guid ownerId,
        string targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.StudyPlans
            .AsNoTracking()
            .Where(p => p.OwnerUserId == ownerId && p.TargetLanguage == targetLanguage)
            .Select(p => (int?)p.Version)
            .MaxAsync(cancellationToken) ?? 0;

    public Task AddPlanAsync(StudyPlan plan, CancellationToken cancellationToken = default)
    {
        dbContext.StudyPlans.Add(plan);
        return Task.CompletedTask;
    }

    public Task AddItemsAsync(IEnumerable<StudyPlanItem> items, CancellationToken cancellationToken = default)
    {
        dbContext.StudyPlanItems.AddRange(items);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
