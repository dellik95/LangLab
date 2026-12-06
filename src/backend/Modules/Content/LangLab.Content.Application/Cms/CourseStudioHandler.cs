using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Languages;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Cms;

public sealed record ExtractSourceResponseDto(
    string FileName,
    string SourceFormat,
    int UnitCount,
    string UnitLabel,
    string ExtractedText,
    int CharacterCount,
    bool WasTruncated,
    IReadOnlyList<string> Warnings);

public sealed record GenerateCourseBlueprintRequestDto(
    string SourceTitle,
    string SourceText,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    int DesiredModulesCount,
    int LessonsPerModule,
    string? AdditionalInstructions);

public sealed record BlueprintLessonDto(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText);

public sealed record BlueprintModuleDto(
    string Title,
    string Summary,
    IReadOnlyList<BlueprintLessonDto> Lessons);

public sealed record CourseBlueprintResponseDto(
    string Title,
    string Slug,
    string Summary,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    IReadOnlyList<BlueprintModuleDto> Modules,
    string ProviderName,
    string ModelName,
    int InputTokens,
    int OutputTokens);

public sealed record CommitCourseBlueprintRequestDto(
    string Title,
    string? Slug,
    string Summary,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string? TargetAudience,
    string? PedagogicalStyle,
    IReadOnlyList<BlueprintModuleDto> Modules);

public sealed record CommitCourseBlueprintResponseDto(
    Guid CourseId,
    string Slug,
    string Title,
    int ModulesCreated,
    int LessonsCreated);

public sealed record GenerateLessonBlocksRequestDto(
    string TopicOrTitle,
    string SourceText,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    string? ExistingHandbookJson);

public sealed record GenerateLessonBlocksResponseDto(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText,
    string ProviderName,
    string ModelName);

public sealed record CustomBlockTemplateDto(
    Guid Id,
    string Name,
    string Description,
    string Category,
    string IconName,
    string? TargetLanguage,
    string BlockJson,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record SaveCustomBlockTemplateRequestDto(
    string Name,
    string? Description,
    string? Category,
    string? IconName,
    string? TargetLanguage,
    string BlockJson);

public sealed class CourseStudioHandler(
    ICmsRepository cmsRepository,
    ISourceDocumentExtractorRegistry extractorRegistry,
    IAiCourseArchitect aiCourseArchitect,
    TargetLanguageValidator languageValidator,
    IClock clock)
{
    public async Task<Outcome<ExtractSourceResponseDto>> ExtractSourceAsync(
        byte[] bytes,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var extracted = await extractorRegistry.ExtractAsync(bytes, fileName, cancellationToken);
            return new ExtractSourceResponseDto(
                extracted.FileName,
                extracted.SourceFormat,
                extracted.UnitCount,
                extracted.UnitLabel,
                extracted.ExtractedText,
                extracted.CharacterCount,
                extracted.WasTruncated,
                extracted.Warnings);
        }
        catch (InvalidOperationException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("file", ex.Message);
        }
    }

    public async Task<Outcome<CourseBlueprintResponseDto>> GenerateCourseBlueprintAsync(
        Guid userId,
        GenerateCourseBlueprintRequestDto request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.SourceTitle) || request.SourceTitle.Trim().Length < 2)
        {
            return (DomainFailure)ValidationFailure.ForField("sourceTitle", "Course topic or source title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SourceText) || request.SourceText.Trim().Length < 10)
        {
            return (DomainFailure)ValidationFailure.ForField("sourceText", "Please upload a file or provide at least 10 characters of material/notes.");
        }

        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        try
        {
            var aiResult = await aiCourseArchitect.GenerateCourseBlueprintAsync(
                new AiCourseBlueprintRequest(
                    RequestedByUserId: userId,
                    SourceTitle: request.SourceTitle.Trim(),
                    SourceText: request.SourceText.Trim(),
                    TargetLanguage: request.TargetLanguage.Trim().ToLowerInvariant(),
                    InstructionLocale: string.Equals(request.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
                    LevelCode: string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant(),
                    TargetAudience: TargetAudiences.Normalize(request.TargetAudience),
                    PedagogicalStyle: PedagogicalStyles.Normalize(request.PedagogicalStyle),
                    DesiredModulesCount: Math.Clamp(request.DesiredModulesCount, 1, 6),
                    LessonsPerModule: Math.Clamp(request.LessonsPerModule, 1, 5),
                    AdditionalInstructions: request.AdditionalInstructions,
                    TraceId: traceId),
                cancellationToken);

            var modules = aiResult.Modules
                .Select(m => new BlueprintModuleDto(
                    m.Title,
                    m.Summary,
                    m.Lessons.Select(l => new BlueprintLessonDto(l.Title, l.Summary, l.ContentJson, l.TheoryText, l.ExamplesText)).ToArray()))
                .ToArray();

            return new CourseBlueprintResponseDto(
                aiResult.Title,
                CourseBlueprint.BuildSafeSlug(aiResult.Slug),
                aiResult.Summary,
                aiResult.TargetLanguage,
                aiResult.InstructionLocale,
                aiResult.LevelCode,
                aiResult.TargetAudience,
                aiResult.PedagogicalStyle,
                modules,
                aiResult.ProviderName,
                aiResult.ModelName,
                aiResult.InputTokens,
                aiResult.OutputTokens);
        }
        catch (InvalidOperationException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("aiGeneration", ex.Message);
        }
    }

    public async Task<Outcome<CommitCourseBlueprintResponseDto>> CommitCourseBlueprintAsync(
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

    public async Task<Outcome<GenerateLessonBlocksResponseDto>> GenerateLessonBlocksAsync(
        Guid userId,
        GenerateLessonBlocksRequestDto request,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.TopicOrTitle))
        {
            return (DomainFailure)ValidationFailure.ForField("topicOrTitle", "Topic or lesson title is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SourceText))
        {
            return (DomainFailure)ValidationFailure.ForField("sourceText", "Source notes or material are required.");
        }

        var langOutcome = await languageValidator.ValidateActiveLanguageAsync(request.TargetLanguage, cancellationToken);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        try
        {
            var res = await aiCourseArchitect.GenerateLessonHandbookAsync(
                new AiLessonHandbookRequest(
                    RequestedByUserId: userId,
                    TopicOrTitle: request.TopicOrTitle.Trim(),
                    SourceText: request.SourceText.Trim(),
                    TargetLanguage: request.TargetLanguage.Trim().ToLowerInvariant(),
                    InstructionLocale: string.Equals(request.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk",
                    LevelCode: string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant(),
                    TargetAudience: TargetAudiences.Normalize(request.TargetAudience),
                    PedagogicalStyle: PedagogicalStyles.Normalize(request.PedagogicalStyle),
                    ExistingHandbookJson: request.ExistingHandbookJson,
                    TraceId: traceId),
                cancellationToken);

            return new GenerateLessonBlocksResponseDto(
                res.Title,
                res.Summary,
                res.ContentJson,
                res.TheoryText,
                res.ExamplesText,
                res.ProviderName,
                res.ModelName);
        }
        catch (InvalidOperationException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("aiGeneration", ex.Message);
        }
    }

    public async Task<IReadOnlyList<CustomBlockTemplateDto>> ListBlockTemplatesAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var items = await cmsRepository.GetCustomBlockTemplatesAsync(targetLanguage, cancellationToken);
        return items.Select(MapTemplate).ToArray();
    }

    public async Task<Outcome<CustomBlockTemplateDto>> CreateBlockTemplateAsync(
        Guid actorUserId,
        SaveCustomBlockTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.BlockJson);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (DomainFailure)ValidationFailure.ForField("blockJson", "BlockJson must be a JSON object.");
            }
        }
        catch (JsonException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("blockJson", $"Invalid BlockJson: {ex.Message}");
        }

        try
        {
            var entity = CustomBlockTemplate.Create(
                request.Name,
                request.Description,
                request.Category,
                request.IconName,
                request.TargetLanguage,
                request.BlockJson,
                actorUserId,
                clock.UtcNow);

            await cmsRepository.AddCustomBlockTemplateAsync(entity, cancellationToken);
            await cmsRepository.SaveChangesAsync(cancellationToken);
            return MapTemplate(entity);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("template", ex.Message);
        }
    }

    public async Task<Outcome<bool>> DeleteBlockTemplateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await cmsRepository.FindCustomBlockTemplateByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Cms.BlockTemplateNotFound", "Block template was not found.");
        }

        await cmsRepository.RemoveCustomBlockTemplateAsync(existing, cancellationToken);
        await cmsRepository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static CustomBlockTemplateDto MapTemplate(CustomBlockTemplate t) => new(
        t.Id,
        t.Name,
        t.Description,
        t.Category,
        t.IconName,
        t.TargetLanguage,
        t.BlockJson,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);
}
