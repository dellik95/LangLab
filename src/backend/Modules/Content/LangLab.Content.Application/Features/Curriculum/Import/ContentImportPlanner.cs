using System.Security.Cryptography;
using System.Text;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Import;

public sealed class ContentImportPlanner(IContentImportRepository repository, DateTimeOffset now, bool publish)
{
    private readonly ContentImportPlan plan = new(repository, now);
    private readonly HashSet<(Guid Module, string Slug)> lessonSlugs = [];
    private readonly HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);

    public async Task<ContentImportPlan> BuildAsync(IReadOnlyList<ImportedCourseInput> inputs, string language, CancellationToken ct)
    {
        if (inputs.Count == 0) throw new InvalidDataException("No matching courses in package.");
        var slugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in inputs)
        {
            ct.ThrowIfCancellationRequested();
            if (!slugs.Add(input.Slug) || input.Modules.Count == 0 ||
                !input.TargetLanguage.Equals(language.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Invalid or duplicate course '{input.SourceKey}'.");

            var course = await PlanCourseAsync(input, ct);
            var modules = await repository.FindModulesByCourseIdAsync(course.Id, ct);
            var lessons = await repository.FindLessonsByCourseIdAsync(course.Id, ct);
            var positions = new ModulePositions(modules, input.Modules);
            var lessonPositions = new LessonPositions(lessons);
            await PlanArchivesAsync(input, modules, lessons, positions, lessonPositions, ct);
            foreach (var item in input.Modules.OrderBy(m => m.Position))
            {
                var module = await PlanModuleAsync(course.Id, item, modules, positions, ct);
                if (item.Lessons.Count == 0 || item.Lessons.Select(l => l.Position).Distinct().Count() != item.Lessons.Count)
                    throw new InvalidDataException($"Invalid lesson list for '{item.SourceKey}'.");
                foreach (var lesson in item.Lessons.OrderBy(l => l.Position))
                    await PlanLessonAsync(module, input, lesson, lessons, lessonPositions, ct);
            }
            positions.Validate();
            lessonPositions.ValidateAndRecord(modules, plan);
            if (publish && course.Status != PublicationStatus.Published)
                plan.Add(_ => { course.Publish(true, course.Version); return Task.CompletedTask; });
        }
        return plan;
    }

    private async Task<ImportMap?> LookupAsync(string key, ImportEntityType type, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > ContentLimits.SourceKeyMaxLength || !keys.Add(key))
            throw new InvalidDataException($"Invalid or duplicate source key '{key}'.");
        var map = await repository.FindImportMapAsync(key, ct);
        if (map != null && map.TargetEntityType != type) throw InvalidMap(key);
        return map;
    }

    private static InvalidDataException InvalidMap(string key) =>
        new($"Missing, conflicting or foreign target for '{key}'.");

    private async Task<Course> PlanCourseAsync(ImportedCourseInput input, CancellationToken ct)
    {
        var key = input.SourceKey;
        var map = await LookupAsync(key, ImportEntityType.Course, ct);
        if (Slug.Create(input.Slug).Value is not Slug slug ||
            Level.Create(input.LevelScale, input.LevelCode).Value is not Level level ||
            Course.Create(slug, LanguageCode.FromTrusted(input.TargetLanguage), input.InstructionLocale, level,
                input.Title, input.Summary, input.CoverUrl, input.Program).Value is not Course candidate)
            throw new InvalidDataException($"Invalid course '{key}'.");

        var course = map == null ? await repository.FindCourseBySlugAsync(input.Slug, ct)
            : await repository.FindCourseByIdAsync(map.TargetId, ct) ?? throw InvalidMap(key);
        if (course == null)
        {
            course = candidate;
            plan.Decide(key, ImportAction.CreateCourse);
            plan.Add(token => repository.AddCourseAsync(candidate, token));
            var hash = ComputeHash($"{input.Slug}|{input.Title}|{input.Summary}");
            plan.Add(token => repository.AddImportMapAsync(ImportMap.Create(key, hash, candidate.Id, ImportEntityType.Course, now), token));
        }
        else
        {
            if (map is null || map.HasManualEdits || course.TargetLanguage != candidate.TargetLanguage)
                throw InvalidMap(key);
            plan.Add(_ => { SyncCourseMetadataIfChanged(course, input, map, now); return Task.CompletedTask; });
        }
        if (input.CoverAssetId is { } coverId) plan.ImageIds.Add(coverId);
        if (course.CoverAssetId != input.CoverAssetId)
            plan.Add(_ =>
            {
                course.SetCoverAsset(input.CoverAssetId, input.CoverUrl);
                return Task.CompletedTask;
            });
        plan.Localize("Course", course.Id, input.Localizations);
        return course;
    }

    private async Task<CourseModule> PlanModuleAsync(Guid courseId, ImportedModuleInput input,
        IReadOnlyList<CourseModule> modules, ModulePositions positions, CancellationToken ct)
    {
        var key = input.SourceKey;
        var map = await LookupAsync(key, ImportEntityType.Module, ct);
        if (CourseModule.Create(courseId, input.Title, input.Summary, input.Position).Value is not CourseModule candidate)
            throw new InvalidDataException($"Invalid module '{key}'.");

        var hash = ComputeHash($"{input.Title}|{input.Summary}|{input.Position}");
        var module = map == null ? candidate : modules.SingleOrDefault(m => m.Id == map.TargetId) ?? throw InvalidMap(key);
        if (map == null)
        {
            plan.Decide(key, ImportAction.CreateModule);
            plan.Add(token => repository.AddModuleAsync(module, token));
            plan.Add(token => repository.AddImportMapAsync(ImportMap.Create(key, hash, module.Id, ImportEntityType.Module, now), token));
        }
        else if (map.HasManualEdits)
        {
            if (module.Position == input.Position) positions.Retain(module);
            plan.Decide(key, ImportAction.Conflict);
            return module;
        }
        else if (module.Position != input.Position)
        {
            plan.Decide(key, ImportAction.MoveModule);
            plan.Move(module, positions.Vacate(module), input.Position);
        }

        else positions.Retain(module);

        var status = publish ? PublicationStatus.Published : module.Status;
        plan.Add(_ =>
        {
            if (module.Title != candidate.Title || module.Summary != candidate.Summary || module.Status != status)
                module.Update(candidate.Title, candidate.Summary, status, module.Version);
            if (map != null && map.SourceHash != hash) map.RecordReimport(hash, now);
            return Task.CompletedTask;
        });
        plan.Localize("Module", module.Id, input.Localizations);
        return module;
    }

    private async Task PlanLessonAsync(CourseModule module, ImportedCourseInput course, ImportedLessonInput input, IReadOnlyList<Lesson> lessons,
        LessonPositions positions, CancellationToken ct)
    {
        var key = input.SourceKey;
        var moduleId = module.Id;
        var map = await LookupAsync(key, ImportEntityType.Lesson, ct);
        if (input.Position < ContentLimits.InitialPosition || Slug.Create(input.Slug).Value is not Slug slug ||
            Lesson.Create(moduleId, slug, input.Title, input.Summary, input.TheoryText, input.ExamplesText,
                input.Position, key, sourceManaged: true, contentJson: input.ContentJson).Value is not Lesson candidate)
            throw new InvalidDataException($"Invalid lesson '{key}'.");

        if (!lessonSlugs.Add((moduleId, slug.Value.ToUpperInvariant())) ||
            lessons.Any(l => l.ModuleId == moduleId && l.Id != map?.TargetId &&
                l.Slug.Equals(slug.Value, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Lesson slug is already in use for '{key}'.");
        var locHashPart = BuildLocalizationsHashPart(input.Localizations);
        var sourceHash = ComputeHash($"{moduleId:N}|{input.Title}|{input.Summary}|{input.TheoryText}|{input.ExamplesText}|{input.ContentJson ?? string.Empty}|{input.Position}|{input.IsDemoPreview}|{locHashPart}");
        var lesson = map == null ? candidate : lessons.SingleOrDefault(l => l.Id == map.TargetId) ?? throw InvalidMap(key);
        if (map?.HasManualEdits == true || !lesson.SourceManaged)
        {
            plan.Decide(key, ImportAction.Conflict);
            return;
        }

        if (input.ContentJson is not null)
            plan.ImageIds.UnionWith(input.ImageIds);
        if (input.ContentJson is not null && (publish ||
            (lesson.Status != PublicationStatus.Archived && module.Status != PublicationStatus.Archived)))
        {
            plan.Lessons.Add(new(lesson.Id, input.Title, key, input.ContentJson, course.LevelScale, course.LevelCode,
                course.InstructionLocale, publish || lesson.Status == PublicationStatus.Published));
        }
        if (map == null)
        {
            plan.Decide(key, ImportAction.CreateLesson);
            plan.Add(token => repository.AddLessonAsync(lesson, token));
            plan.Add(token => repository.AddImportMapAsync(ImportMap.Create(key, sourceHash, lesson.Id, ImportEntityType.Lesson, now), token));
        }
        else if (map.SourceHash == sourceHash && (!publish || lesson.Status == PublicationStatus.Published))
        {
            plan.Decide(key, ImportAction.SkipLesson);
            return;
        }
        else if (lesson.ModuleId == moduleId && lesson.Position == candidate.Position &&
            lesson.Title == candidate.Title && lesson.Summary == candidate.Summary &&
            lesson.TheoryText == candidate.TheoryText && lesson.ExamplesText == candidate.ExamplesText &&
            lesson.ContentJson == candidate.ContentJson && lesson.IsDemoPreview == input.IsDemoPreview &&
            (!publish || lesson.Status == PublicationStatus.Published))
        {
            // A new fingerprint alone must not invalidate an offline learner's expected version.
            plan.Decide(key, ImportAction.RefreshLessonMetadata);
            plan.Add(_ => { map.RecordReimport(sourceHash, now); return Task.CompletedTask; });
            plan.Localize("Lesson", lesson.Id, input.Localizations);
            return;
        }
        else
        {
            plan.Decide(key, ImportAction.UpdateLesson);
            plan.Add(_ =>
            {
                if (lesson.ModuleId != moduleId) lesson.MoveToModule(moduleId, input.Position);
                lesson.UpdateFromImport(input.Title, input.Summary, input.TheoryText, input.ExamplesText, input.Position, input.ContentJson);
                map.RecordReimport(sourceHash, now);
                return Task.CompletedTask;
            });
        }
        if (publish || lesson.Status != PublicationStatus.Archived)
            positions.Assign(lesson.Id, moduleId, input.Position);
        plan.Add(_ =>
        {
            if (lesson.IsDemoPreview != input.IsDemoPreview) lesson.SetDemoPreview(input.IsDemoPreview);
            if (publish && lesson.Status != PublicationStatus.Published)
                lesson.Update(lesson.Title, lesson.Summary, lesson.TheoryText, lesson.ExamplesText, lesson.Position,
                    PublicationStatus.Published, lesson.Version, markManuallyEdited: false);
            return Task.CompletedTask;
        });
        plan.Localize("Lesson", lesson.Id, input.Localizations);
    }

    private async Task PlanArchivesAsync(ImportedCourseInput input, IReadOnlyList<CourseModule> modules,
        IReadOnlyList<Lesson> lessons, ModulePositions positions, LessonPositions lessonPositions, CancellationToken ct)
    {
        if (input.ArchiveSourceKeys.Count == 0) return;
        foreach (var key in input.ArchiveSourceKeys)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > ContentLimits.SourceKeyMaxLength || !keys.Add(key))
                throw InvalidMap(key);
        }

        // A fresh database has no rows for retired keys. Never retire content from a different course.
        var maps = new Dictionary<Guid, ImportMap>();
        var owned = modules.Select(m => m.Id).Concat(lessons.Select(l => l.Id)).ToHashSet();
        foreach (var map in await repository.FindImportMapsBySourceKeysAsync(input.ArchiveSourceKeys, ct))
        {
            if (map.HasManualEdits || !owned.Contains(map.TargetId) || !maps.TryAdd(map.TargetId, map))
                throw InvalidMap(map.SourceKey);
        }
        var retiring = maps.Keys;

        foreach (var lesson in lessons.Where(l => retiring.Contains(l.Id)))
        {
            var key = maps[lesson.Id].SourceKey;
            if (!lesson.SourceManaged || maps[lesson.Id].TargetEntityType != ImportEntityType.Lesson) throw InvalidMap(key);
            if (lesson.Status == PublicationStatus.Archived) continue;
            lessonPositions.Archive(lesson);
            plan.Decide(key, ImportAction.ArchiveLesson);
            plan.Add(_ =>
            {
                if (lesson.IsDemoPreview) lesson.SetDemoPreview(false);
                lesson.Update(lesson.Title, lesson.Summary, lesson.TheoryText, lesson.ExamplesText, lesson.Position,
                    PublicationStatus.Archived, lesson.Version, markManuallyEdited: false);
                return Task.CompletedTask;
            });
        }
        foreach (var module in modules.Where(m => retiring.Contains(m.Id)))
        {
            var key = maps[module.Id].SourceKey;
            if (maps[module.Id].TargetEntityType != ImportEntityType.Module ||
                lessons.Any(l => l.ModuleId == module.Id && !retiring.Contains(l.Id) && l.Status != PublicationStatus.Archived))
                throw InvalidMap(key);
            if (module.Status == PublicationStatus.Archived) continue;
            plan.Decide(key, ImportAction.ArchiveModule);
            plan.Move(module, positions.Vacate(module), positions.Allocate());
            plan.Add(_ => { module.Archive(); return Task.CompletedTask; });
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
        DateTimeOffset now)
    {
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
}
