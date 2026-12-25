using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Placement.Domain.Entities;
using LangLab.Placement.Domain.Enums;

namespace LangLab.Placement.Application.Features.Placement;

public interface IPlacementRepository
{
    Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestActiveAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
