using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

internal sealed record ModuleMatch(CoursePackageModuleDto Module, int Position, CourseModule? Existing,
    Dictionary<string, Lesson> Lessons);

internal sealed record CoursePackagePlan(int ModulesToCreate, int ModulesToUpdate, int LessonsToCreate,
    int LessonsToUpdate, IReadOnlyList<ContentImportDiffItemDto> Diff, IReadOnlyList<ModuleMatch> Matches)
{
    internal static CoursePackagePlan Build(CoursePackageDto package, Course? existingCourse, List<string> errors)
    {
        var modulesList = package.Modules ?? [];
        var diffItems = new List<ContentImportDiffItemDto>();
        int modulesToCreate = 0, modulesToUpdate = 0, lessonsToCreate = 0, lessonsToUpdate = 0;

        if (existingCourse is null)
        {
            diffItems.Add(new ContentImportDiffItemDto("Course", package.Slug, "Create", $"New course '{package.Title}' ({package.TargetLanguage} {package.LevelCode})"));
        }
        else
        {
            if (!string.Equals(existingCourse.TargetLanguage.Value, package.TargetLanguage, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Cannot change existing course targetLanguage from '{existingCourse.TargetLanguage.Value}' to '{package.TargetLanguage}'.");
            }
            diffItems.Add(new ContentImportDiffItemDto("Course", existingCourse.Slug, "Update", $"Update metadata for '{package.Title}'"));
        }

        var existingModulesByPos = existingCourse?.Modules.ToDictionary(m => m.Position) ?? new Dictionary<int, CourseModule>();

        var matches = new List<ModuleMatch>();
        for (var mIdx = 0; mIdx < modulesList.Count && errors.Count == 0; mIdx++)
        {
            var modDto = modulesList[mIdx];
            var pos = modDto.Position > 0 ? modDto.Position : mIdx + 1;
            var existingMod = existingModulesByPos.GetValueOrDefault(pos);

            if (existingMod is null)
            {
                modulesToCreate++;
                diffItems.Add(new ContentImportDiffItemDto("Module", $"#{pos}", "Create", modDto.Title));
            }
            else
            {
                modulesToUpdate++;
                diffItems.Add(new ContentImportDiffItemDto("Module", $"#{pos}", "Update", modDto.Title));
            }

            var existingLessonsBySlug = existingMod?.Lessons.ToDictionary(l => l.Slug, StringComparer.OrdinalIgnoreCase)
                ?? new Dictionary<string, Lesson>(StringComparer.OrdinalIgnoreCase);

            matches.Add(new(modDto, pos, existingMod, existingLessonsBySlug));
            var included = (modDto.Lessons ?? []).Select(l => l.Slug.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var reserved = existingLessonsBySlug.Values.Where(l => !included.Contains(l.Slug)).Select(l => l.Position).ToHashSet();
            foreach (var (index, lesDto) in (modDto.Lessons ?? []).Index())
            {
                if (reserved.Contains(lesDto.Position > 0 ? lesDto.Position : index + 1))
                    errors.Add($"Lesson '{lesDto.Slug}' would overlap a lesson omitted from module {pos}.");
                if (existingLessonsBySlug.ContainsKey(lesDto.Slug.Trim().ToLowerInvariant()))
                {
                    lessonsToUpdate++;
                    diffItems.Add(new ContentImportDiffItemDto("Lesson", lesDto.Slug, "Update", lesDto.Title));
                }
                else
                {
                    lessonsToCreate++;
                    diffItems.Add(new ContentImportDiffItemDto("Lesson", lesDto.Slug, "Create", lesDto.Title));
                }
            }
        }

        return new(modulesToCreate, modulesToUpdate, lessonsToCreate, lessonsToUpdate, diffItems, matches);
    }

    internal async Task<DomainFailure?> ApplyAsync(ICoursePackages repository, CoursePackageDto package, Course? existingCourse,
        LanguageCode targetLang, Slug courseSlug, Level level, CancellationToken cancellationToken)
    {
        Course course;
        if (existingCourse is null)
        {
            var createdOutcome = Course.Create(
                courseSlug,
                targetLang,
                string.IsNullOrWhiteSpace(package.InstructionLocale) ? "uk" : package.InstructionLocale,
                level,
                package.Title,
                package.Summary ?? string.Empty,
                package.CoverUrl);
            if (createdOutcome.Value is DomainFailure cf)
            {
                return cf;
            }
            course = (Course)createdOutcome.Value!;
            await repository.AddCourseAsync(course, cancellationToken);
        }
        else
        {
            course = existingCourse;
            course.UpdateMetadata(
                package.Title,
                package.Summary ?? string.Empty,
                level,
                string.IsNullOrWhiteSpace(package.InstructionLocale) ? course.InstructionLocale : package.InstructionLocale,
                package.CoverUrl ?? course.CoverUrl,
                course.Version);
        }

        foreach (var (modDto, pos, existingMod, existingLessonsBySlug) in Matches)
        {
            CourseModule module;
            if (existingMod is null)
            {
                var modOutcome = CourseModule.Create(course.Id, modDto.Title, modDto.Summary ?? string.Empty, pos);
                if (modOutcome.Value is DomainFailure mf) return mf;
                module = (CourseModule)modOutcome.Value!;
                await repository.AddModuleAsync(module, cancellationToken);
            }
            else
            {
                module = existingMod;
                var modStatus = Enum.TryParse<PublicationStatus>(modDto.Status, true, out var ms) ? ms : module.Status;
                module.Update(modDto.Title, modDto.Summary ?? string.Empty, modStatus, module.Version);
            }

            var lPos = 1;
            foreach (var lesDto in modDto.Lessons ?? [])
            {
                var posVal = lesDto.Position > 0 ? lesDto.Position : lPos;
                lPos++;

                if (existingLessonsBySlug.TryGetValue(lesDto.Slug.Trim().ToLowerInvariant(), out var existingLesson))
                {
                    if (existingLesson.Position != posVal) existingLesson.SetPosition(posVal);
                    existingLesson.UpdateContentBlocks(
                        lesDto.ContentJson,
                        lesDto.Title,
                        lesDto.Summary ?? string.Empty,
                        lesDto.TheoryText ?? string.Empty,
                        lesDto.ExamplesText ?? string.Empty,
                        lesDto.IsDemoPreview);
                }
                else
                {
                    var lSlugOutcome = Slug.Create(lesDto.Slug);
                    if (lSlugOutcome.Value is DomainFailure lsf) return lsf;
                    var lOutcome = Lesson.Create(
                        module.Id,
                        (Slug)lSlugOutcome.Value!,
                        lesDto.Title,
                        lesDto.Summary ?? string.Empty,
                        lesDto.TheoryText ?? string.Empty,
                        lesDto.ExamplesText ?? string.Empty,
                        posVal,
                        contentJson: lesDto.ContentJson);
                    if (lOutcome.Value is DomainFailure lf) return lf;
                    var createdLesson = (Lesson)lOutcome.Value!;
                    if (lesDto.IsDemoPreview) createdLesson.SetDemoPreview(true);
                    await repository.AddLessonAsync(createdLesson, cancellationToken);
                }
            }
        }
        return null;
    }
}
