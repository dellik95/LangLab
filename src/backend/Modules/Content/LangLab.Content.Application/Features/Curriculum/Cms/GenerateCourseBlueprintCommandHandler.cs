using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class GenerateCourseBlueprintCommandHandler(
    IAiCourseArchitect aiCourseArchitect,
    TargetLanguageValidator languageValidator)
{
    public async Task<Outcome<CourseBlueprintResponseDto>> HandleAsync(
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

        if (request.DesiredModulesCount < 0 || request.LessonsPerModule < 0)
            return (DomainFailure)ValidationFailure.ForField("structure", "Counts must be positive or zero for automatic sizing.");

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
                    DesiredModulesCount: request.DesiredModulesCount,
                    LessonsPerModule: request.LessonsPerModule,
                    AdditionalInstructions: request.AdditionalInstructions,
                    TraceId: traceId,
                    OutlineOnly: request.OutlineOnly),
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
}
