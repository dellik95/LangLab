using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class UpsertTranslationCommandHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public async Task<Outcome<TranslationFieldPairDto>> HandleAsync(
        UpsertTranslationRequest request,
        CancellationToken ct = default)
    {
        var entityType = ContentTagLink.NormalizeEntityType(request.EntityType);
        var field = LocalizedText.NormalizeField(request.Field);
        var locale = LocalizedText.NormalizeLocale(request.Locale);
        var trimmed = (request.Value ?? string.Empty).Trim();
        if (!string.Equals(entityType, request.EntityType?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(field, request.Field?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(locale, request.Locale?.Trim(), StringComparison.OrdinalIgnoreCase) ||
            field == TranslationSource.ProgramField && entityType != TranslationSource.Course)
            return (DomainFailure)ValidationFailure.ForField(nameof(request.Field), "Unsupported translation target.");

        var source = await repository.FindTranslationSourceAsync(entityType, request.EntityId, ct);
        if (source is null)
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.TranslationTargetMissing, "Translation target was not found.");

        var existing = await repository.FindLocalizedTextAsync(entityType, request.EntityId, field, locale, ct);
        if (string.IsNullOrEmpty(trimmed))
        {
            // Empty value clears override -> falls back to base locale (#85 [H02])
            if (existing is not null)
            {
                await repository.RemoveLocalizedTextAsync(existing, ct);
                await repository.SaveChangesAsync(ct);
            }
        }
        else if (existing is null)
        {
            await repository.AddLocalizedTextAsync(
                LocalizedText.Create(entityType, request.EntityId, field, locale, trimmed, clock.UtcNow),
                ct);
            await repository.SaveChangesAsync(ct);
        }
        else
        {
            existing.UpdateValue(trimmed, clock.UtcNow);
            await repository.SaveChangesAsync(ct);
        }

        return source.Pair(entityType, request.EntityId, field, locale, trimmed);
    }
}
