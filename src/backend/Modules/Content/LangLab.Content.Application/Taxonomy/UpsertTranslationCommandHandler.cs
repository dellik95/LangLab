using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Taxonomy;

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

        var pairs = await repository.GetCourseTranslationsAsync(null, locale, ct);
        var match = pairs.FirstOrDefault(p => p.EntityType == entityType && p.EntityId == request.EntityId && p.Field == field);
        return match ?? new TranslationFieldPairDto(
            entityType,
            request.EntityId,
            field,
            "uk",
            string.Empty,
            locale,
            trimmed,
            trimmed,
            UsingFallback: string.IsNullOrEmpty(trimmed));
    }
}
