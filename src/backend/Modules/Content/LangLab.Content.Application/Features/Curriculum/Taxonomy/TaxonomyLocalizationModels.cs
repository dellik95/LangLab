using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed record ContentCategoryDto(Guid Id, string Slug, string Name, string Description, int DisplayOrder, int CourseCount);
public sealed record CreateCategoryRequest(string Name, string? Slug, string? Description, int DisplayOrder = 0);
public sealed record ContentTagDto(Guid Id, string Slug, string Name, int UsageCount);
public sealed record CreateTagRequest(string Name, string? Slug);
public sealed record AssignTagRequest(string EntityType, Guid EntityId, Guid TagId);
public sealed record AssignCourseCategoryRequest(Guid CourseId, Guid? CategoryId);
public sealed record TranslationFieldPairDto(
    string EntityType,
    Guid EntityId,
    string Field,
    string BaseLocale,
    string BaseValue,
    string TargetLocale,
    string TranslatedValue,
    string EffectiveValue,
    bool UsingFallback);
public sealed record UpsertTranslationRequest(
    string EntityType,
    Guid EntityId,
    string Field,
    string Locale,
    string? Value);
public sealed record CourseTaxonomySummaryDto(
    Guid CourseId,
    string Title,
    string Summary,
    string TargetLanguage,
    string Status,
    Guid? CategoryId,
    string? CategorySlug,
    string? CategoryName,
    IReadOnlyList<ContentTagDto> Tags);
