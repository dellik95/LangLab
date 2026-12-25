using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public interface IGrammarRepository
{
    Task<IReadOnlyList<GrammarTopic>> ListPublishedAsync(
        LanguageCode targetLanguage,
        string? levelCode = null,
        string? category = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<GrammarTopic?> FindBySlugAsync(
        LanguageCode targetLanguage,
        string slug,
        bool includeDrafts = false,
        CancellationToken cancellationToken = default);

    Task<GrammarTopic?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> SlugExistsAsync(LanguageCode targetLanguage, string slug, CancellationToken cancellationToken = default);
    Task AddAsync(GrammarTopic topic, CancellationToken cancellationToken = default);
    Task DeleteAsync(GrammarTopic topic, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
