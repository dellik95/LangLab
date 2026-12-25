using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.Cms.CoursePackageFormat;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ImportCoursePackageCommandHandler(
    ICoursePackages repository,
    TargetLanguageValidator languageValidator,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = true
    };

    public async Task<Outcome<ContentImportResultDto>> HandleAsync(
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

        await CoursePackageValidation.ValidateAsync(package, repository, errors, warnings, cancellationToken);
        var existingCourse = slugOutcome.Value is Slug validSlug
            ? await repository.FindCourseTreeBySlugAsync(validSlug.Value, cancellationToken)
            : null;

        var plan = CoursePackagePlan.Build(package, existingCourse, errors);
        var (modulesToCreate, modulesToUpdate, lessonsToCreate, lessonsToUpdate, diffItems, _) = plan;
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

            if (await plan.ApplyAsync(repository, package, existingCourse, targetLang, courseSlug, level, cancellationToken) is { } failure)
                return failure;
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
}
