using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Languages;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public sealed class ContentImportExportHandler(
    ICmsRepository repository,
    TargetLanguageValidator languageValidator,
    IClock clock)
{
    private const string PackageSchema = "langlab.course-package.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public async Task<Outcome<CoursePackageDto>> ExportCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseTreeByIdAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var modules = course.Modules
            .OrderBy(m => m.Position)
            .Select(m => new CoursePackageModuleDto(
                m.Title,
                m.Summary,
                m.Position,
                m.Status.ToString(),
                m.Lessons
                    .OrderBy(l => l.Position)
                    .Select(l => new CoursePackageLessonDto(
                        l.Slug,
                        l.Title,
                        l.Summary,
                        l.TheoryText,
                        l.ExamplesText,
                        l.ContentJson,
                        l.Position,
                        l.Status.ToString(),
                        l.IsDemoPreview))
                    .ToArray()))
            .ToArray();

        return new CoursePackageDto(
            Schema: PackageSchema,
            ExportedAtUtc: clock.UtcNow,
            Slug: course.Slug,
            TargetLanguage: course.TargetLanguage.Value,
            InstructionLocale: course.InstructionLocale,
            LevelScale: course.LevelScale,
            LevelCode: course.LevelCode,
            Title: course.Title,
            Summary: course.Summary,
            CoverUrl: course.CoverUrl,
            Status: course.Status.ToString(),
            Modules: modules);
    }

    public async Task<Outcome<ContentImportResultDto>> ImportCoursePackageAsync(
        ImportCoursePackageRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.PackageJson))
        {
            return (DomainFailure)ValidationFailure.ForField("packageJson", "Package JSON is required.", ContentErrorCodes.ContentImportInvalid);
        }

        CoursePackageDto? package;
        try
        {
            package = JsonSerializer.Deserialize<CoursePackageDto>(request.PackageJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("packageJson", $"Invalid JSON: {ex.Message}", ContentErrorCodes.ContentImportInvalid);
        }

        if (package is null || string.IsNullOrWhiteSpace(package.Slug) || string.IsNullOrWhiteSpace(package.Title))
        {
            return (DomainFailure)ValidationFailure.ForField("packageJson", "Course package must include slug and title.", ContentErrorCodes.ContentImportInvalid);
        }

        var errors = new List<string>();
        var warnings = new List<string>();
        var diffItems = new List<ContentImportDiffItemDto>();

        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(package.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            errors.Add(langFailure.GetMessage());
        }

        var slugOutcome = Slug.Create(package.Slug);
        if (slugOutcome.Value is DomainFailure slugFailure)
        {
            errors.Add(slugFailure.GetMessage());
        }

        var levelOutcome = Level.Create(
            string.IsNullOrWhiteSpace(package.LevelScale) ? "CEFR" : package.LevelScale,
            string.IsNullOrWhiteSpace(package.LevelCode) ? "A1" : package.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            errors.Add(levelFailure.GetMessage());
        }

        var modulesList = package.Modules ?? [];
        if (modulesList.Count == 0)
        {
            warnings.Add("Course package contains no modules.");
        }

        foreach (var mod in modulesList)
        {
            foreach (var les in mod.Lessons ?? [])
            {
                if (!string.IsNullOrWhiteSpace(les.ContentJson))
                {
                    var blockErr = await LessonBlocksValidator.ValidateAsync(les.ContentJson, repository, cancellationToken);
                    if (blockErr is not null)
                    {
                        errors.Add($"Lesson '{les.Slug}': {blockErr}");
                    }
                }
            }
        }

        var existingCourse = slugOutcome.Value is Slug validSlug
            ? await repository.FindCourseTreeBySlugAsync(validSlug.Value, cancellationToken)
            : null;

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

        for (var mIdx = 0; mIdx < modulesList.Count; mIdx++)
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

            foreach (var lesDto in modDto.Lessons ?? [])
            {
                if (existingLessonsBySlug.ContainsKey(lesDto.Slug))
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

        var nowUtc = clock.UtcNow;
        var jobStatus = errors.Count > 0
            ? ContentImportJobStatus.Failed
            : request.DryRun ? ContentImportJobStatus.Preview : ContentImportJobStatus.Completed;

        if (!request.DryRun && errors.Count == 0)
        {
            var langProfile = (Contracts.LanguageProfileDto)langOutcome.Value!;
            var targetLang = LanguageCode.FromTrusted(langProfile.Code);
            var courseSlug = (Slug)slugOutcome.Value!;
            var level = (Level)levelOutcome.Value!;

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

            for (var mIdx = 0; mIdx < modulesList.Count; mIdx++)
            {
                var modDto = modulesList[mIdx];
                var pos = modDto.Position > 0 ? modDto.Position : mIdx + 1;
                var existingMod = existingModulesByPos.GetValueOrDefault(pos);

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

                var existingLessonsBySlug = existingMod?.Lessons.ToDictionary(l => l.Slug, StringComparer.OrdinalIgnoreCase)
                    ?? new Dictionary<string, Lesson>(StringComparer.OrdinalIgnoreCase);

                var lPos = 1;
                foreach (var lesDto in modDto.Lessons ?? [])
                {
                    var posVal = lesDto.Position > 0 ? lesDto.Position : lPos;
                    lPos++;

                    if (existingLessonsBySlug.TryGetValue(lesDto.Slug, out var existingLesson))
                    {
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
        }

        var summaryJson = JsonSerializer.Serialize(new
        {
            package.Slug,
            modulesToCreate,
            modulesToUpdate,
            lessonsToCreate,
            lessonsToUpdate,
            warningsCount = warnings.Count,
            errorsCount = errors.Count
        }, JsonOptions);

        var job = ContentImportJob.Create(
            kind: "CoursePackage",
            adapterName: PackageSchema,
            targetLanguage: string.IsNullOrWhiteSpace(package.TargetLanguage) ? "es" : package.TargetLanguage,
            status: jobStatus,
            dryRun: request.DryRun,
            summaryReportJson: summaryJson,
            errorLogJson: errors.Count > 0 ? JsonSerializer.Serialize(errors, JsonOptions) : null,
            executedBy: adminUserId,
            createdAtUtc: nowUtc);

        await repository.AddImportJobAsync(job, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        if (!request.DryRun && errors.Count == 0)
        {
            await repository.InvalidateCatalogCacheAsync(cancellationToken);
        }

        return new ContentImportResultDto(
            JobId: job.Id,
            DryRun: request.DryRun,
            Status: job.Status.ToString(),
            TargetLanguage: job.TargetLanguage,
            CourseSlug: package.Slug,
            ModulesToCreate: modulesToCreate,
            ModulesToUpdate: modulesToUpdate,
            LessonsToCreate: lessonsToCreate,
            LessonsToUpdate: lessonsToUpdate,
            DiffItems: diffItems,
            Warnings: warnings,
            Errors: errors,
            CreatedAtUtc: nowUtc);
    }

    public async Task<IReadOnlyList<ContentImportJobDto>> ListJobsAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        var jobs = await repository.GetRecentImportJobsAsync(Math.Clamp(limit, 1, 50), cancellationToken);
        return jobs.Select(j => new ContentImportJobDto(
            j.Id,
            j.Kind,
            j.AdapterName,
            j.TargetLanguage,
            j.Status.ToString(),
            j.DryRun,
            j.SummaryReportJson,
            j.ErrorLogJson,
            j.ExecutedBy,
            j.CreatedAtUtc)).ToArray();
    }
}
