using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminCoursesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class CreateAdminCourseCommandHandler(
    IAdminContentRepository repository,
    TargetLanguageValidator languageValidator)
{
    public async Task<Outcome<AdminCourseDetailDto>> HandleAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        var slugOutcome = Slug.Create(request.Slug);
        if (slugOutcome.Value is DomainFailure slugFailure)
        {
            return slugFailure;
        }

        var levelOutcome = Level.Create(request.LevelScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var instructionLocale = NormalizeInstructionLocale(request.InstructionLocale);
        if (instructionLocale is null)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.InstructionLocale,
                "Instruction locale must be 'uk' or 'en'.");
        }

        var slug = (Slug)slugOutcome.Value!;
        if (await repository.CourseSlugExistsAsync(slug.Value, cancellationToken))
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseDuplicateSlug,
                $"Course with slug '{slug.Value}' already exists.");
        }

        var langProfile = (Contracts.LanguageProfileDto)langOutcome.Value!;
        var level = (Level)levelOutcome.Value!;

        var courseOutcome = Course.Create(
            slug,
            LanguageCode.FromTrusted(langProfile.Code),
            instructionLocale,
            level,
            request.Title,
            request.Summary,
            request.CoverUrl,
            request.Program);

        if (courseOutcome.Value is DomainFailure createFailure)
        {
            return createFailure;
        }

        var course = (Course)courseOutcome.Value!;
        await repository.AddCourseAsync(course, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);

        return MapDetail(course);
    }
}
