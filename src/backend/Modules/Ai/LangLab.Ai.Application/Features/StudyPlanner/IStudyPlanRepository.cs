using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public interface IStudyPlanRepository
{
    Task<StudyPlan?> GetActivePlanAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task<StudyPlan?> GetLatestDraftPlanAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task<StudyPlan?> FindPlanByIdAsync(Guid planId, bool includeItems, CancellationToken cancellationToken = default);
    Task<(StudyPlan Plan, StudyPlanItem Item)?> FindPlanItemByIdAsync(Guid itemId, CancellationToken cancellationToken = default);
    Task<int> GetLatestVersionAsync(Guid ownerId, string targetLanguage, CancellationToken cancellationToken = default);
    Task AddPlanAsync(StudyPlan plan, CancellationToken cancellationToken = default);
    Task AddItemsAsync(IEnumerable<StudyPlanItem> items, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
