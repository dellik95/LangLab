using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class CommitCourseBlueprintCommandHandler(
    ICmsRepository cmsRepository,
    TargetLanguageValidator languageValidator,
    IClock clock)
{
    public async Task<Outcome<CommitCourseBlueprintResponseDto>> HandleAsync(
        Guid actorUserId,
        CommitCourseBlueprintRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        CourseBlueprint blueprint;
        try
        {
            var domainModules = (request.Modules ?? [])
                .Select(m => new BlueprintModule(
                    m.Title,
                    m.Summary,
                    (m.Lessons ?? [])
                        .Select(l => new BlueprintLesson(l.Title, l.Summary, l.ContentJson, l.TheoryText, l.ExamplesText))
                        .ToArray()))
                .ToArray();

            blueprint = CourseBlueprint.Create(
                request.Title,
                request.Slug,
                request.Summary,
                request.TargetLanguage,
                request.InstructionLocale,
                request.LevelCode,
                request.TargetAudience,
                request.PedagogicalStyle,
                domainModules);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("blueprint", ex.Message);
        }

        foreach (var mod in blueprint.Modules)
        {
            if (mod.Lessons.Count == 0)
            {
                return (DomainFailure)ValidationFailure.ForField("modules", $"Module '{mod.Title}' must contain at least one lesson.");
            }

            foreach (var les in mod.Lessons)
            {
                if (string.IsNullOrWhiteSpace(les.ContentJson))
                    return (DomainFailure)ValidationFailure.ForField("contentJson", $"Lesson '{les.Title}' is awaiting generation.");

                var validationError = await LessonBlocksValidator.ValidateAsync(les.ContentJson, cmsRepository, cancellationToken);
                if (validationError is not null)
                {
                    return (DomainFailure)ValidationFailure.ForField("contentJson", $"Lesson '{les.Title}': {validationError}");
                }
            }
        }

        var finalSlug = blueprint.Slug;
        var existing = await cmsRepository.FindCourseTreeBySlugAsync(finalSlug, cancellationToken);
        if (existing is not null)
        {
            finalSlug = $"{finalSlug}-{Guid.CreateVersion7().ToString("N")[..6]}";
        }

        var now = clock.UtcNow;
        var slugOutcome = Slug.Create(finalSlug);
        if (slugOutcome.Value is DomainFailure sf) return sf;

        var levelOutcome = Level.Create("CEFR", blueprint.LevelCode);
        if (levelOutcome.Value is DomainFailure lf) return lf;

        var courseOutcome = Course.Create(
            (Slug)slugOutcome.Value!,
            LanguageCode.FromTrusted(blueprint.TargetLanguage),
            blueprint.InstructionLocale,
            (Level)levelOutcome.Value!,
            blueprint.Title,
            blueprint.Summary);
        if (courseOutcome.Value is DomainFailure cf) return cf;

        var course = (Course)courseOutcome.Value!;
        await cmsRepository.AddCourseAsync(course, cancellationToken);

        var totalLessons = 0;
        var moduleOrder = 1;
        foreach (var modDto in blueprint.Modules)
        {
            var modOutcome = CourseModule.Create(course.Id, modDto.Title, modDto.Summary, moduleOrder++);
            if (modOutcome.Value is DomainFailure mf) return mf;

            var module = (CourseModule)modOutcome.Value!;
            await cmsRepository.AddModuleAsync(module, cancellationToken);

            var lessonOrder = 1;
            foreach (var lesDto in modDto.Lessons)
            {
                var lessonSlugBase = CourseBlueprint.BuildSafeSlug(lesDto.Title);
                var lessonSlugOutcome = Slug.Create($"{lessonSlugBase}-{moduleOrder - 1}-{lessonOrder}");
                if (lessonSlugOutcome.Value is DomainFailure lsf) return lsf;

                var lessonOutcome = Lesson.Create(
                    module.Id,
                    (Slug)lessonSlugOutcome.Value!,
                    lesDto.Title,
                    lesDto.Summary,
                    lesDto.TheoryText,
                    lesDto.ExamplesText,
                    lessonOrder++,
                    contentJson: lesDto.ContentJson);
                if (lessonOutcome.Value is DomainFailure lcf) return lcf;

                var lesson = (Lesson)lessonOutcome.Value!;
                await cmsRepository.AddLessonAsync(lesson, cancellationToken);

                var rev = LessonRevision.Create(
                    lesson.Id,
                    blueprint.TargetLanguage,
                    revisionNumber: 1,
                    lesson.Title,
                    lesson.Summary,
                    lesson.TheoryText,
                    lesson.ExamplesText,
                    lesson.ContentJson,
                    changeSummary: "Initial AI Course Studio blueprint",
                    isPublishedSnapshot: false,
                    createdBy: actorUserId,
                    createdAtUtc: now);
                await cmsRepository.AddRevisionAsync(rev, cancellationToken);
                totalLessons++;
            }
        }

        await cmsRepository.SaveChangesAsync(cancellationToken);
        await cmsRepository.InvalidateCatalogCacheAsync(cancellationToken);

        return new CommitCourseBlueprintResponseDto(
            course.Id,
            course.Slug,
            course.Title,
            blueprint.Modules.Count,
            totalLessons);
    }
}
