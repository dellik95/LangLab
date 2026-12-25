using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

public interface IMistakeRepository
{
    Task<UserMistake?> FindAsync(
        Guid userId,
        LanguageCode targetLanguage,
        MistakeSourceType sourceType,
        Guid sourceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserMistake>> GetActiveByUserAndLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task<int> CountMasteredAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task AddAsync(UserMistake mistake, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
