using System.Security.Cryptography;
using System.Text;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Languages;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.ContentImporter;

public sealed class ContentImportEngine(
    IContentImportRepository repository,
    TargetLanguageValidator languageValidator,
    TimeProvider timeProvider)
{
    public async Task<ImportSummaryReport> RunAsync(
        IContentSourceAdapter adapter,
        string sourcePath,
        string targetLanguage,
        bool dryRun,
        bool publishImported = false,
        string? levelFilter = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        var errors = new List<string>();

        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(targetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            errors.Add($"Target language '{targetLanguage}' is invalid or disabled: {langFailure}");
            return new ImportSummaryReport(
                adapter.AdapterName,
                targetLanguage,
                dryRun,
                0,
                0,
                0,
                0,
                0,
                0,
                warnings,
                errors);
        }

        var courses = await adapter.ReadAsync(sourcePath, targetLanguage, cancellationToken);
        if (!string.IsNullOrWhiteSpace(levelFilter) &&
            !string.Equals(levelFilter.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            var expectedLevel = levelFilter.Trim();
            courses = courses
                .Where(c => string.Equals(c.LevelCode, expectedLevel, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        var now = timeProvider.GetUtcNow();

        var createdCourses = 0;
        var createdModules = 0;
        var createdLessons = 0;
        var updatedLessons = 0;
        var skippedLessons = 0;
        var conflicts = 0;

        var pendingModuleRepositions = new List<(CourseModule Module, int TargetPosition)>();

        foreach (var courseInput in courses)
        {
            var (course, courseCreated) = await EnsureCourseAsync(courseInput, dryRun, now, errors);
            if (courseCreated)
            {
                createdCourses++;
            }

            if (course is null)
            {
                continue;
            }

            if (!dryRun)
            {
                await SyncLocalizationsAsync("Course", course.Id, courseInput.Localizations, now, cancellationToken);
            }

            var activeModuleIds = new HashSet<Guid>();
            var activeLessonIds = new HashSet<Guid>();

            foreach (var moduleInput in courseInput.Modules.OrderBy(m => m.Position))
            {
                var (module, moduleCreated) = await EnsureModuleAsync(
                    course.Id, moduleInput, dryRun, publishImported, now, errors, pendingModuleRepositions);
                if (moduleCreated)
                {
                    createdModules++;
                }

                if (module is null)
                {
                    continue;
                }

                activeModuleIds.Add(module.Id);
                if (!dryRun)
                {
                    await SyncLocalizationsAsync("Module", module.Id, moduleInput.Localizations, now, cancellationToken);
                }

                foreach (var lessonInput in moduleInput.Lessons.OrderBy(l => l.Position))
                {
                    var (action, lessonId) = await SyncLessonAsync(
                        module.Id,
                        lessonInput,
                        dryRun,
                        publishImported,
                        now,
                        warnings,
                        errors,
                        cancellationToken);

                    if (lessonId.HasValue)
                    {
                        activeLessonIds.Add(lessonId.Value);
                    }

                    switch (action)
                    {
                        case LessonSyncAction.Created:
                            createdLessons++;
                            break;
                        case LessonSyncAction.Updated:
                            updatedLessons++;
                            break;
                        case LessonSyncAction.Skipped:
                            skippedLessons++;
                            break;
                        case LessonSyncAction.Conflict:
                            conflicts++;
                            break;
                    }
                }
            }

            if (!dryRun)
            {
                await ArchiveObsoleteSourceManagedEntitiesAsync(
                    course.Id,
                    activeModuleIds,
                    activeLessonIds,
                    pendingModuleRepositions,
                    cancellationToken);
            }

            if (publishImported && !dryRun && course.Status != PublicationStatus.Published)
            {
                var hasAnyLesson = courseInput.Modules.Any(m => m.Lessons.Count > 0);
                course.Publish(hasAnyLesson, course.Version);
            }
        }

        if (!dryRun && errors.Count == 0)
        {
            if (pendingModuleRepositions.Count > 0)
            {
                // Two-phase reorder avoids EF Core unique-index (CourseId, Position) cycles when modules swap positions.
                for (var i = 0; i < pendingModuleRepositions.Count; i++)
                {
                    pendingModuleRepositions[i].Module.SetPosition(10_000 + i);
                }

                await repository.SaveChangesAsync(cancellationToken);

                foreach (var (module, targetPosition) in pendingModuleRepositions)
                {
                    module.SetPosition(targetPosition);
                }
            }

            await repository.SaveChangesAsync(cancellationToken);
        }

        return new ImportSummaryReport(
            adapter.AdapterName,
            targetLanguage,
            dryRun,
            createdCourses,
            createdModules,
            createdLessons,
            updatedLessons,
            skippedLessons,
            conflicts,
            warnings,
            errors);
    }

    private async Task<(Course? Course, bool Created)> EnsureCourseAsync(
        ImportedCourseInput input,
        bool dryRun,
        DateTimeOffset now,
        List<string> errors)
    {
        var existingMap = await repository.FindImportMapAsync(input.SourceKey);
        if (existingMap is not null)
        {
            var existingCourse = await repository.FindCourseByIdAsync(existingMap.TargetId);
            if (existingCourse is not null)
            {
                SyncCourseMetadataIfChanged(existingCourse, input, existingMap, dryRun, now);
                return (existingCourse, false);
            }
        }

        var bySlug = await repository.FindCourseBySlugAsync(input.Slug);
        if (bySlug is not null)
        {
            SyncCourseMetadataIfChanged(bySlug, input, null, dryRun, now);
            return (bySlug, false);
        }

        var slugOutcome = Slug.Create(input.Slug);
        var levelOutcome = Level.Create(input.LevelScale, input.LevelCode);
        if (slugOutcome.Value is DomainFailure || levelOutcome.Value is DomainFailure)
        {
            errors.Add($"Invalid course metadata for '{input.SourceKey}'.");
            return (null, false);
        }

        var courseOutcome = Course.Create(
            (Slug)slugOutcome.Value!,
            LanguageCode.FromTrusted(input.TargetLanguage),
            input.InstructionLocale,
            (Level)levelOutcome.Value!,
            input.Title,
            input.Summary,
            input.CoverUrl,
            input.Program);

        if (courseOutcome.Value is DomainFailure failure)
        {
            errors.Add($"Failed to create course '{input.SourceKey}': {failure}");
            return (null, false);
        }

        var course = (Course)courseOutcome.Value!;
        if (!dryRun)
        {
            await repository.AddCourseAsync(course);
            await repository.AddImportMapAsync(ImportMap.Create(
                input.SourceKey,
                ComputeHash($"{input.Slug}|{input.Title}|{input.Summary}"),
                course.Id,
                ImportEntityType.Course,
                now));
        }

        return (course, true);
    }

    private async Task<(CourseModule? Module, bool Created)> EnsureModuleAsync(
        Guid courseId,
        ImportedModuleInput input,
        bool dryRun,
        bool publishImported,
        DateTimeOffset now,
        List<string> errors,
        List<(CourseModule Module, int TargetPosition)> pendingModuleRepositions)
    {
        var existingMap = await repository.FindImportMapAsync(input.SourceKey);
        if (existingMap is not null)
        {
            var existing = await repository.FindModuleByIdAsync(existingMap.TargetId);
            if (existing is not null)
            {
                if (!dryRun)
                {
                    var targetStatus = publishImported ? PublicationStatus.Published : existing.Status;
                    var changed = !string.Equals(existing.Title, input.Title.Trim(), StringComparison.Ordinal) ||
                                  !string.Equals(existing.Summary, input.Summary.Trim(), StringComparison.Ordinal) ||
                                  existing.Status != targetStatus;
                    if (changed)
                    {
                        existing.Update(input.Title, input.Summary, targetStatus, existing.Version);
                    }
                    if (existing.Position != input.Position)
                    {
                        pendingModuleRepositions.Add((existing, input.Position));
                    }
                    var modHash = ComputeHash($"{input.Title}|{input.Summary}|{input.Position}");
                    if (!string.Equals(existingMap.SourceHash, modHash, StringComparison.Ordinal))
                    {
                        existingMap.RecordReimport(modHash, now);
                    }
                }
                return (existing, false);
            }
        }

        var moduleOutcome = CourseModule.Create(courseId, input.Title, input.Summary, input.Position);
        if (moduleOutcome.Value is DomainFailure failure)
        {
            errors.Add($"Failed to create module '{input.SourceKey}': {failure}");
            return (null, false);
        }

        var module = (CourseModule)moduleOutcome.Value!;
        if (publishImported)
        {
            module.Update(module.Title, module.Summary, PublicationStatus.Published, module.Version);
        }

        if (!dryRun)
        {
            await repository.AddModuleAsync(module);
            await repository.AddImportMapAsync(ImportMap.Create(
                input.SourceKey,
                ComputeHash($"{input.Title}|{input.Summary}|{input.Position}"),
                module.Id,
                ImportEntityType.Module,
                now));
        }

        return (module, true);
    }

    private async Task<(LessonSyncAction Action, Guid? LessonId)> SyncLessonAsync(
        Guid moduleId,
        ImportedLessonInput input,
        bool dryRun,
        bool publishImported,
        DateTimeOffset now,
        List<string> warnings,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        var locHashPart = BuildLocalizationsHashPart(input.Localizations);
        var sourceHash = ComputeHash($"{moduleId:N}|{input.Title}|{input.Summary}|{input.TheoryText}|{input.ExamplesText}|{input.ContentJson ?? string.Empty}|{input.Position}|{input.IsDemoPreview}|{locHashPart}");
        var existingMap = await repository.FindImportMapAsync(input.SourceKey, cancellationToken);

        if (existingMap is not null)
        {
            var existingLesson = await repository.FindLessonByIdAsync(existingMap.TargetId, cancellationToken);
            if (existingLesson is not null)
            {
                if (existingMap.HasManualEdits || !existingLesson.SourceManaged)
                {
                    warnings.Add($"Skipped manually edited lesson '{input.SourceKey}' (conflict preserved).");
                    return (LessonSyncAction.Conflict, existingLesson.Id);
                }

                if (string.Equals(existingMap.SourceHash, sourceHash, StringComparison.Ordinal))
                {
                    return (LessonSyncAction.Skipped, existingLesson.Id);
                }

                if (!dryRun)
                {
                    if (existingLesson.ModuleId != moduleId)
                    {
                        existingLesson.MoveToModule(moduleId, input.Position);
                    }

                    existingLesson.UpdateFromImport(
                        input.Title,
                        input.Summary,
                        input.TheoryText,
                        input.ExamplesText,
                        input.Position,
                        input.ContentJson);

                    if (existingLesson.IsDemoPreview != input.IsDemoPreview)
                    {
                        existingLesson.SetDemoPreview(input.IsDemoPreview);
                    }

                    if (publishImported && existingLesson.Status != PublicationStatus.Published)
                    {
                        existingLesson.Update(
                            existingLesson.Title,
                            existingLesson.Summary,
                            existingLesson.TheoryText,
                            existingLesson.ExamplesText,
                            existingLesson.Position,
                            PublicationStatus.Published,
                            existingLesson.Version,
                            markManuallyEdited: false);
                    }

                    await SyncLocalizationsAsync("Lesson", existingLesson.Id, input.Localizations, now, cancellationToken);
                    existingMap.RecordReimport(sourceHash, now);
                }

                return (LessonSyncAction.Updated, existingLesson.Id);
            }
        }

        var slugOutcome = Slug.Create(input.Slug);
        if (slugOutcome.Value is DomainFailure slugFailure)
        {
            errors.Add($"Invalid lesson slug '{input.Slug}' for '{input.SourceKey}': {slugFailure}");
            return (LessonSyncAction.Error, null);
        }

        var lessonOutcome = Lesson.Create(
            moduleId,
            (Slug)slugOutcome.Value!,
            input.Title,
            input.Summary,
            input.TheoryText,
            input.ExamplesText,
            input.Position,
            input.SourceKey,
            sourceManaged: true,
            contentJson: input.ContentJson);

        if (lessonOutcome.Value is DomainFailure failure)
        {
            errors.Add($"Failed to create lesson '{input.SourceKey}': {failure}");
            return (LessonSyncAction.Error, null);
        }

        var lesson = (Lesson)lessonOutcome.Value!;
        if (input.IsDemoPreview)
        {
            lesson.SetDemoPreview(true);
        }
        if (publishImported)
        {
            lesson.Update(
                lesson.Title,
                lesson.Summary,
                lesson.TheoryText,
                lesson.ExamplesText,
                lesson.Position,
                PublicationStatus.Published,
                lesson.Version,
                markManuallyEdited: false);
        }

        if (!dryRun)
        {
            await repository.AddLessonAsync(lesson, cancellationToken);
            await repository.AddImportMapAsync(
                ImportMap.Create(input.SourceKey, sourceHash, lesson.Id, ImportEntityType.Lesson, now),
                cancellationToken);
            await SyncLocalizationsAsync("Lesson", lesson.Id, input.Localizations, now, cancellationToken);
        }

        return (LessonSyncAction.Created, lesson.Id);
    }

    private async Task SyncLocalizationsAsync(
        string entityType,
        Guid entityId,
        IReadOnlyDictionary<string, LocalizedMetadataInput>? localizations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (localizations is null || localizations.Count == 0)
        {
            return;
        }

        foreach (var (locale, meta) in localizations)
        {
            if (string.IsNullOrWhiteSpace(locale))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(meta.Title))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "title", locale, meta.Title, now, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(meta.Summary))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "summary", locale, meta.Summary, now, cancellationToken);
            }

            if (!string.IsNullOrWhiteSpace(meta.Program) && string.Equals(entityType, "Course", StringComparison.OrdinalIgnoreCase))
            {
                await repository.UpsertLocalizedTextAsync(entityType, entityId, "program", locale, meta.Program, now, cancellationToken);
            }
        }
    }

    private async Task ArchiveObsoleteSourceManagedEntitiesAsync(
        Guid courseId,
        HashSet<Guid> activeModuleIds,
        HashSet<Guid> activeLessonIds,
        List<(CourseModule Module, int TargetPosition)> pendingModuleRepositions,
        CancellationToken cancellationToken)
    {
        var existingLessons = await repository.FindLessonsByCourseIdAsync(courseId, cancellationToken);
        var obsoleteLessons = existingLessons
            .Where(l => l.SourceManaged && !activeLessonIds.Contains(l.Id) && l.Status != PublicationStatus.Archived)
            .ToList();

        if (obsoleteLessons.Count > 0)
        {
            var maps = await repository.FindImportMapsByTargetIdsAsync(
                obsoleteLessons.Select(l => l.Id).ToArray(),
                cancellationToken);

            foreach (var lesson in obsoleteLessons)
            {
                if (maps.TryGetValue(lesson.Id, out var map) && map.HasManualEdits)
                {
                    continue;
                }

                if (lesson.IsDemoPreview)
                {
                    lesson.SetDemoPreview(false);
                }

                lesson.Update(
                    lesson.Title,
                    lesson.Summary,
                    lesson.TheoryText,
                    lesson.ExamplesText,
                    lesson.Position,
                    PublicationStatus.Archived,
                    lesson.Version,
                    markManuallyEdited: false);
            }
        }

        var existingModules = await repository.FindModulesByCourseIdAsync(courseId, cancellationToken);
        var obsoleteModules = existingModules
            .Where(m => !activeModuleIds.Contains(m.Id) && m.Status != PublicationStatus.Archived)
            .ToList();

        if (obsoleteModules.Count > 0)
        {
            var maps = await repository.FindImportMapsByTargetIdsAsync(
                obsoleteModules.Select(m => m.Id).ToArray(),
                cancellationToken);

            var archivePos = 20_000;
            foreach (var mod in obsoleteModules)
            {
                if (!maps.ContainsKey(mod.Id) || maps[mod.Id].HasManualEdits)
                {
                    continue;
                }

                mod.Update(mod.Title, mod.Summary, PublicationStatus.Archived, mod.Version);
                pendingModuleRepositions.Add((mod, archivePos++));
            }
        }
    }

    private static string BuildLocalizationsHashPart(IReadOnlyDictionary<string, LocalizedMetadataInput>? localizations)
    {
        if (localizations is null || localizations.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(
            ';',
            localizations
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => $"{kv.Key}:{kv.Value.Title}|{kv.Value.Summary}|{kv.Value.Program}"));
    }

    private static void SyncCourseMetadataIfChanged(
        Course existingCourse,
        ImportedCourseInput input,
        ImportMap? existingMap,
        bool dryRun,
        DateTimeOffset now)
    {
        if (dryRun)
        {
            return;
        }

        var normalizedCover = string.IsNullOrWhiteSpace(input.CoverUrl) ? null : input.CoverUrl.Trim();
        var normalizedProgram = string.IsNullOrWhiteSpace(input.Program) ? null : input.Program.Trim();
        var changed = !string.Equals(existingCourse.Title, input.Title.Trim(), StringComparison.Ordinal) ||
                      !string.Equals(existingCourse.Summary, input.Summary.Trim(), StringComparison.Ordinal) ||
                      !string.Equals(existingCourse.CoverUrl, normalizedCover, StringComparison.Ordinal) ||
                      !string.Equals(existingCourse.Program, normalizedProgram, StringComparison.Ordinal);

        if (changed && Level.Create(input.LevelScale, input.LevelCode).Value is Level level)
        {
            existingCourse.UpdateMetadata(
                input.Title,
                input.Summary,
                level,
                input.InstructionLocale,
                normalizedCover,
                existingCourse.Version,
                normalizedProgram);
            existingMap?.RecordReimport(ComputeHash($"{input.Slug}|{input.Title}|{input.Summary}|{normalizedCover}|{normalizedProgram}"), now);
        }
    }

    private static string ComputeHash(string payload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(bytes);
    }

    private enum LessonSyncAction
    {
        Created,
        Updated,
        Skipped,
        Conflict,
        Error
    }
}
