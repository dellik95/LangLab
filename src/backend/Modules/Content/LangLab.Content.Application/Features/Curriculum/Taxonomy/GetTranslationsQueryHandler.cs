using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class GetTranslationsQueryHandler(ITaxonomyRepository repository)
{
    public Task<IReadOnlyList<TranslationFieldPairDto>> HandleAsync(
        Guid? courseId,
        string targetLocale,
        CancellationToken ct = default) =>
        repository.GetCourseTranslationsAsync(courseId, LocalizedText.NormalizeLocale(targetLocale), ct);
}
