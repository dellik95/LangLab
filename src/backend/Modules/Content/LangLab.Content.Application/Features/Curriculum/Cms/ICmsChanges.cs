using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface ICmsChanges
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default);
}
